using System.Globalization;
using System.Net;
using System.Text;
using GTE.Application.Interfaces;
using GTE.Domain.WorkItems;

namespace GTE.Application.WorkItems.CargaMasiva;

/// <summary>Resultado de validar una fila: el plan para escribirla, o los errores que lo impiden.</summary>
public record FilaCargaValidada(
    FilaCargaCruda Cruda, WorkItemCargaPlan? Plan, IReadOnlyList<string> Errores)
{
    public bool EsValida => Errores.Count == 0 && Plan is not null;
}

/// <summary>
/// Reglas de la carga masiva de work items. Es una funcion pura sobre las filas ya leidas y los
/// catalogos ya cargados -- sin base de datos ni Excel -- para poder probarla fila por fila y
/// para que la validacion previa y la importacion apliquen EXACTAMENTE lo mismo.
///
/// Todo el archivo se valida y reporta junto: quien carga corrige de una vez en vez de ir
/// descubriendo un error por intento. La importacion exige cero errores (todo o nada).
/// </summary>
public static class ValidadorCargaMasiva
{
    public const string EstatusPendiente = "Pendiente";

    public const string EstatusTerminado = "Terminado";

    /// <summary>Antes de esta fecha casi seguro es un error de captura (ej. 1900 por una celda vacia).</summary>
    private static readonly DateOnly FechaMinima = new(2020, 1, 1);

    /// <summary>Tope del rango de una fila: el tiempo se reparte dia por dia y no debe explotar en filas.</summary>
    private const int MaximoDiasPorFila = 366;

    public static IReadOnlyList<FilaCargaValidada> Validar(
        IReadOnlyList<FilaCargaCruda> filas, ContextoValidacionCarga contexto, DateOnly hoy)
    {
        var catalogos = contexto.Catalogos;

        var proyectos = IndexarUnicos(catalogos.Proyectos, p => p.Clave);
        var tipos = IndexarUnicos(catalogos.Tipos, t => t.Nombre);
        var prioridades = IndexarUnicos(catalogos.Prioridades, p => p.Nombre);
        var complejidades = IndexarUnicos(catalogos.Complejidades, c => c.Nombre);
        var usuarios = IndexarUsuarios(catalogos.Usuarios);
        var complejidadPorDefecto = catalogos.Complejidades.Count > 0 ? catalogos.Complejidades[0].Id : (int?)null;

        var existentes = new HashSet<(int, string, int, DateOnly)>(
            contexto.Existentes.Select(e => (e.IdProyecto, e.TituloNormalizado, e.IdAsignado, e.FechaInicio)));
        var vistosEnArchivo = new Dictionary<(int, string, int, DateOnly), int>();

        var resultado = new List<FilaCargaValidada>(filas.Count);

        foreach (var fila in filas)
        {
            var errores = new List<string>();

            // ---- Catalogos ----
            var proyecto = BuscarProyecto(fila.Proyecto, proyectos, errores);
            var tipo = BuscarEnCatalogo(fila.Tipo, "Tipo", tipos, t => t.Id, obligatorio: true, errores);
            var prioridad = BuscarEnCatalogo(fila.Prioridad, "Prioridad", prioridades, p => p.Id, obligatorio: true, errores);
            var complejidad = BuscarEnCatalogo(fila.Complejidad, "Complejidad", complejidades, c => c.Id, obligatorio: false, errores);
            var asignado = BuscarUsuario(fila.Asignado, usuarios, errores);

            // ---- Texto ----
            var titulo = LimpiarTitulo(fila.Titulo);
            if (titulo.Length == 0)
            {
                errores.Add("Titulo: es obligatorio.");
            }
            else if (titulo.Length > LimitesCargaMasiva.MaximoCaracteresTitulo)
            {
                errores.Add($"Titulo: maximo {LimitesCargaMasiva.MaximoCaracteresTitulo} caracteres (trae {titulo.Length}).");
            }

            var descripcion = fila.Descripcion?.Trim();
            if (descripcion is { Length: > LimitesCargaMasiva.MaximoCaracteresDescripcion })
            {
                errores.Add($"Descripcion: maximo {LimitesCargaMasiva.MaximoCaracteresDescripcion} caracteres.");
            }

            // Descripcion del avance: va en cada registro de tiempo; una sola linea de texto plano.
            var avance = LimpiarTitulo(fila.DescripcionAvance);
            if (avance.Length > LimitesCargaMasiva.MaximoCaracteresAvance)
            {
                errores.Add($"Descripcion avance: maximo {LimitesCargaMasiva.MaximoCaracteresAvance} caracteres (trae {avance.Length}).");
            }

            // ---- Estatus ----
            var idEstatus = ResolverEstatus(fila.Estatus, errores);

            // ---- Fechas y horas ----
            var inicio = ResolverFecha(fila.FechaInicio, fila.FechaInicioOriginal, "Fecha inicio", obligatoria: true, hoy, errores);
            var fin = ResolverFecha(fila.FechaFin, fila.FechaFinOriginal, "Fecha fin", obligatoria: false, hoy, errores);

            if (idEstatus == EstatusWorkItem.Terminado && fin is null && string.IsNullOrWhiteSpace(fila.FechaFinOriginal))
            {
                errores.Add("Fecha fin: es obligatoria cuando el estatus es Terminado.");
            }
            if (idEstatus == EstatusWorkItem.Pendiente && (fin is not null || !string.IsNullOrWhiteSpace(fila.FechaFinOriginal)))
            {
                errores.Add("Fecha fin: debe ir vacia cuando el estatus es Pendiente.");
            }
            if (inicio is not null && fin is not null && fin < inicio)
            {
                errores.Add("Fecha fin: no puede ser anterior a la fecha de inicio.");
            }

            int? minutosTotales = null;
            var horasOpcionales = idEstatus == EstatusWorkItem.Pendiente;
            if (fila.Horas is null)
            {
                if (!string.IsNullOrWhiteSpace(fila.HorasOriginal))
                {
                    errores.Add($"Horas: \"{fila.HorasOriginal}\" no es un numero.");
                }
                else if (!horasOpcionales)
                {
                    errores.Add("Horas: es obligatorio.");
                }
            }
            else if (fila.Horas <= 0)
            {
                errores.Add("Horas: deben ser mayores a cero.");
            }
            else
            {
                minutosTotales = (int)Math.Round(fila.Horas.Value * 60m, MidpointRounding.AwayFromZero);
                if (minutosTotales < 1)
                {
                    errores.Add("Horas: el minimo es 1 minuto (0.02 horas).");
                    minutosTotales = null;
                }
            }

            // ---- Tiempo repartido por dia ----
            IReadOnlyList<RegistroTiempoCarga>? tiempos = null;
            if (inicio is not null && minutosTotales is not null && errores.All(e => !e.StartsWith("Fecha", StringComparison.Ordinal)))
            {
                var finEfectivo = fin ?? hoy;
                var (reparto, errorReparto) = PlanificadorTiempoCarga.Distribuir(inicio.Value, finEfectivo, minutosTotales.Value);
                if (errorReparto is not null)
                {
                    errores.Add(errorReparto);
                }
                else
                {
                    tiempos = reparto;
                }
            }

            // ---- Reglas contra datos vivos ----
            if (proyecto is not null && asignado is not null && titulo.Length > 0 && inicio is not null)
            {
                var llave = (proyecto.IdProyecto, Normalizar(titulo), asignado.IdUsuario, inicio.Value);
                if (existentes.Contains(llave))
                {
                    errores.Add("Ya existe un work item con el mismo proyecto, titulo, asignado y fecha de inicio (se omite para no duplicar).");
                }
                else if (vistosEnArchivo.TryGetValue(llave, out var filaPrevia))
                {
                    errores.Add($"Duplicada con la fila {filaPrevia} (mismo proyecto, titulo, asignado y fecha de inicio).");
                }
                else
                {
                    vistosEnArchivo[llave] = fila.NumeroFila;
                }
            }

            // ---- Plan ----
            WorkItemCargaPlan? plan = null;
            if (errores.Count == 0)
            {
                var idComplejidad = complejidad ?? complejidadPorDefecto;
                (int Minutos, decimal? Puntos)? presupuesto = null;
                if (idComplejidad is not null && asignado!.IdNivel is not null
                    && contexto.Matriz.TryGetValue((idComplejidad.Value, asignado.IdNivel.Value), out var celda))
                {
                    presupuesto = (celda.Minutos, celda.Puntos);
                }

                plan = new WorkItemCargaPlan(
                    fila.NumeroFila,
                    Folio: string.Empty,   // lo asigna el handler al importar, en orden de fila
                    tipo!.Value,
                    proyecto!.IdProyecto,
                    titulo,
                    DescripcionAHtml(descripcion),
                    prioridad!.Value,
                    idComplejidad,
                    asignado!.IdUsuario,
                    idEstatus!.Value,
                    inicio!.Value.ToDateTime(TimeOnly.MinValue),
                    fin?.ToDateTime(TimeOnly.MinValue),
                    presupuesto?.Puntos,
                    presupuesto?.Minutos,
                    tiempos ?? [],
                    avance.Length == 0 ? LimitesCargaMasiva.DescripcionAvancePorDefecto : avance);
            }

            resultado.Add(new FilaCargaValidada(fila, plan, errores));
        }

        return resultado;
    }

    // ---------- Busquedas en catalogo ----------

    private static ProyectoCarga? BuscarProyecto(
        string? valor, IReadOnlyDictionary<string, ProyectoCarga?> indice, List<string> errores)
    {
        if (string.IsNullOrWhiteSpace(valor))
        {
            errores.Add("Proyecto: es obligatorio.");
            return null;
        }

        // Se acepta "CLAVE" y tambien "CLAVE - Nombre" por si alguien pega la linea del catalogo.
        var clave = valor.Contains(" - ", StringComparison.Ordinal) ? valor[..valor.IndexOf(" - ", StringComparison.Ordinal)] : valor;
        var llave = Normalizar(clave);
        if (indice.TryGetValue(llave, out var proyecto) && proyecto is not null)
        {
            return proyecto;
        }

        errores.Add(indice.ContainsKey(llave)
            ? $"Proyecto: la clave \"{clave.Trim()}\" esta repetida en el catalogo; avise al administrador."
            : $"Proyecto: \"{valor.Trim()}\" no existe, esta inactivo o ya no admite elementos nuevos (use la lista de la hoja Catalogos).");
        return null;
    }

    private static int? BuscarEnCatalogo(
        string? valor, string campo, IReadOnlyDictionary<string, ElementoCatalogoCarga?> indice,
        Func<ElementoCatalogoCarga, int> id, bool obligatorio, List<string> errores)
    {
        if (string.IsNullOrWhiteSpace(valor))
        {
            if (obligatorio)
            {
                errores.Add($"{campo}: es obligatorio.");
            }
            return null;
        }

        var llave = Normalizar(valor);
        if (indice.TryGetValue(llave, out var elemento) && elemento is not null)
        {
            return id(elemento);
        }

        errores.Add($"{campo}: \"{valor.Trim()}\" no es un valor del catalogo (use la lista de la hoja Catalogos).");
        return null;
    }

    private static UsuarioCarga? BuscarUsuario(
        string? valor, IReadOnlyDictionary<string, UsuarioCarga?> indice, List<string> errores)
    {
        if (string.IsNullOrWhiteSpace(valor))
        {
            errores.Add("Asignado: es obligatorio (las horas se registran a nombre de esa persona).");
            return null;
        }

        var llave = Normalizar(valor);
        if (indice.TryGetValue(llave, out var usuario))
        {
            if (usuario is not null)
            {
                return usuario;
            }

            errores.Add($"Asignado: hay mas de una persona llamada \"{valor.Trim()}\"; elija la opcion con correo de la lista.");
            return null;
        }

        errores.Add($"Asignado: \"{valor.Trim()}\" no existe o esta inactivo (use la lista de la hoja Catalogos).");
        return null;
    }

    private static int? ResolverEstatus(string? valor, List<string> errores)
    {
        if (string.IsNullOrWhiteSpace(valor))
        {
            errores.Add("Estatus: es obligatorio (Pendiente o Terminado).");
            return null;
        }

        var llave = Normalizar(valor);
        if (llave == Normalizar(EstatusTerminado))
        {
            return EstatusWorkItem.Terminado;
        }
        if (llave == Normalizar(EstatusPendiente))
        {
            return EstatusWorkItem.Pendiente;
        }

        errores.Add($"Estatus: \"{valor.Trim()}\" no es valido; la carga solo admite Pendiente o Terminado.");
        return null;
    }

    private static DateOnly? ResolverFecha(
        DateTime? valor, string? original, string campo, bool obligatoria, DateOnly hoy, List<string> errores)
    {
        if (valor is null)
        {
            if (string.IsNullOrWhiteSpace(original))
            {
                if (obligatoria)
                {
                    errores.Add($"{campo}: es obligatoria.");
                }
            }
            else
            {
                errores.Add($"{campo}: \"{original.Trim()}\" no es una fecha valida (use dd/mm/aaaa).");
            }
            return null;
        }

        var fecha = DateOnly.FromDateTime(valor.Value);
        if (fecha < FechaMinima)
        {
            errores.Add($"{campo}: {fecha:dd/MM/yyyy} es demasiado antigua (minimo {FechaMinima:dd/MM/yyyy}).");
            return null;
        }
        if (fecha > hoy)
        {
            errores.Add($"{campo}: {fecha:dd/MM/yyyy} esta en el futuro; la carga es solo de trabajo ya realizado.");
            return null;
        }
        return fecha;
    }

    // ---------- Texto ----------

    /// <summary>
    /// Nombres para comparar: sin acentos, sin mayusculas y con los espacios colapsados, porque
    /// quien teclea (o pega) en Excel no respeta ninguna de las tres cosas.
    /// </summary>
    public static string Normalizar(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto))
        {
            return string.Empty;
        }

        var descompuesto = texto.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(descompuesto.Length);
        var espacioPendiente = false;
        foreach (var c in descompuesto)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }
            if (char.IsWhiteSpace(c))
            {
                espacioPendiente = sb.Length > 0;
                continue;
            }
            if (espacioPendiente)
            {
                sb.Append(' ');
                espacioPendiente = false;
            }
            sb.Append(char.ToLowerInvariant(c));
        }
        return sb.ToString();
    }

    /// <summary>El titulo es una sola linea de texto plano: sin saltos ni caracteres de control.</summary>
    private static string LimpiarTitulo(string? titulo)
    {
        if (string.IsNullOrWhiteSpace(titulo))
        {
            return string.Empty;
        }

        var sb = new StringBuilder(titulo.Length);
        foreach (var c in titulo)
        {
            sb.Append(char.IsControl(c) ? ' ' : c);
        }
        return string.Join(' ', sb.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    /// <summary>
    /// La descripcion de un work item es HTML del editor enriquecido; en Excel llega como texto
    /// plano. Se codifica (nada de lo que traiga la celda se interpreta como etiqueta) y cada
    /// linea pasa a un parrafo. El handler la pasa ademas por el sanitizador, igual que el alta.
    /// </summary>
    private static string? DescripcionAHtml(string? descripcion)
    {
        if (string.IsNullOrWhiteSpace(descripcion))
        {
            return null;
        }

        var parrafos = descripcion
            .Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n')
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(linea => $"<p>{WebUtility.HtmlEncode(linea)}</p>");
        return string.Concat(parrafos);
    }

    // ---------- Indices ----------

    /// <summary>
    /// Nombre normalizado -> elemento; si dos elementos comparten nombre queda null, para poder
    /// decir "esta repetido" en vez de elegir uno al azar.
    /// </summary>
    private static Dictionary<string, T?> IndexarUnicos<T>(IEnumerable<T> elementos, Func<T, string> nombre)
        where T : class
    {
        var indice = new Dictionary<string, T?>();
        foreach (var elemento in elementos)
        {
            var llave = Normalizar(nombre(elemento));
            indice[llave] = indice.ContainsKey(llave) ? null : elemento;
        }
        return indice;
    }

    /// <summary>
    /// Usuarios por la etiqueta de la plantilla (<see cref="EtiquetaUsuario"/>) y, ademas, por el
    /// nombre solo cuando es unico. Dos personas con el mismo nombre solo se distinguen por la
    /// etiqueta con correo.
    /// </summary>
    private static Dictionary<string, UsuarioCarga?> IndexarUsuarios(IReadOnlyList<UsuarioCarga> usuarios)
    {
        var indice = new Dictionary<string, UsuarioCarga?>();
        var porNombre = usuarios.GroupBy(u => Normalizar(u.Nombre)).ToDictionary(g => g.Key, g => g.ToList());

        foreach (var usuario in usuarios)
        {
            indice[Normalizar(EtiquetaUsuario(usuario, porNombre[Normalizar(usuario.Nombre)].Count > 1))] = usuario;
        }
        foreach (var (nombre, lista) in porNombre)
        {
            indice.TryAdd(nombre, lista.Count == 1 ? lista[0] : null);
        }
        return indice;
    }

    /// <summary>Lo que se ve en la lista desplegable: el nombre, o nombre y correo si hay homonimos.</summary>
    public static string EtiquetaUsuario(UsuarioCarga usuario, bool hayHomonimos)
        => hayHomonimos && !string.IsNullOrWhiteSpace(usuario.Correo)
            ? $"{usuario.Nombre} ({usuario.Correo})"
            : usuario.Nombre;
}

/// <summary>Reparte las horas de un work item en registros de tiempo por dia.</summary>
public static class PlanificadorTiempoCarga
{
    /// <summary>
    /// Reparte <paramref name="minutosTotales"/> entre los dias HABILES (lunes a viernes) del rango;
    /// si el rango solo tiene fin de semana, entre sus dias. Reparto parejo: el residuo va de a un
    /// minuto a los primeros dias, de modo que la suma es exacta. Si hay menos minutos que dias,
    /// solo se usan los primeros dias (no se crean registros de cero minutos).
    /// </summary>
    public static (IReadOnlyList<RegistroTiempoCarga> Registros, string? Error) Distribuir(
        DateOnly inicio, DateOnly fin, int minutosTotales)
    {
        if (fin < inicio)
        {
            return ([], "Fecha fin: no puede ser anterior a la fecha de inicio.");
        }

        var dias = fin.DayNumber - inicio.DayNumber + 1;
        if (dias > 366)
        {
            return ([], $"El rango de fechas abarca {dias} dias; el maximo por fila es 366. Divida el trabajo en varias filas.");
        }

        var todos = Enumerable.Range(0, dias).Select(i => inicio.AddDays(i)).ToList();
        var habiles = todos.Where(d => d.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday)).ToList();
        var candidatos = habiles.Count > 0 ? habiles : todos;

        var usados = Math.Min(candidatos.Count, minutosTotales);
        var baseMinutos = minutosTotales / usados;
        var residuo = minutosTotales % usados;

        if (baseMinutos + (residuo > 0 ? 1 : 0) > 1440)
        {
            return ([], $"Horas: {minutosTotales / 60m:0.##} h no caben entre {inicio:dd/MM/yyyy} y {fin:dd/MM/yyyy} " +
                        "(maximo 24 h por dia habil). Amplie el rango de fechas o reduzca las horas.");
        }

        var registros = new List<RegistroTiempoCarga>(usados);
        for (var i = 0; i < usados; i++)
        {
            registros.Add(new RegistroTiempoCarga(candidatos[i], baseMinutos + (i < residuo ? 1 : 0)));
        }
        return (registros, null);
    }
}

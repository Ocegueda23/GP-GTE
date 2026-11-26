using System.Globalization;
using ClosedXML.Excel;
using GTE.Application.Interfaces;
using GTE.Application.WorkItems.CargaMasiva;
using GTE.Domain.WorkItems;

namespace GTE.Infrastructure.Services;

/// <summary>
/// Plantilla de carga masiva de work items (generacion y lectura con ClosedXML).
///
/// Tres hojas: Instrucciones (como llenarla), WorkItems (la captura, con listas desplegables
/// y validaciones de Excel) y Catalogos (lo que ofrecen las listas, vigente al descargar).
/// Las validaciones de Excel son ayuda para quien captura; la autoridad es siempre el servidor
/// (ValidadorCargaMasiva), porque el archivo se puede editar o armar por fuera de la plantilla.
/// </summary>
public class PlantillaCargaWorkItemsClosedXml : IPlantillaCargaWorkItems
{
    private const string HojaCaptura = "WorkItems";
    private const string HojaCatalogos = "Catalogos";
    private const string HojaInstrucciones = "Instrucciones";

    /// <summary>Filas con lista y validacion ya aplicadas en la plantilla (ligeramente arriba del maximo).</summary>
    private const int UltimaFilaFormato = LimitesCargaMasiva.MaximoFilas + 1;

    /// <summary>Tope de filas que se recorren al leer, para que un libro con formato hasta el millon no cuelgue la API.</summary>
    private const int MaximoFilasRecorridas = 20_000;

    private static readonly Columna[] Columnas =
    [
        new("Proyecto", true, 14, "Clave del proyecto. Elija de la lista."),
        new("Tipo", true, 14, "Tipo de work item. Elija de la lista."),
        new("Titulo", true, 50, "Resumen en una linea (maximo 200 caracteres)."),
        new("Descripcion", false, 50, "Detalle opcional (texto simple)."),
        new("Prioridad", true, 12, "Elija de la lista."),
        new("Complejidad", false, 14, "Opcional. Si va vacia se usa la menor."),
        new("Asignado", true, 30, "Persona que hizo el trabajo; a ella se le registran las horas."),
        new("Estatus", true, 14, "Pendiente o Terminado."),
        new("Fecha inicio", true, 14, "Dia en que arranco (dd/mm/aaaa). No puede ser futura."),
        new("Fecha fin", false, 14, "Dia en que termino. Obligatoria si es Terminado; vacia si es Pendiente."),
        new("Horas", false, 10, "Horas trabajadas en total (ej. 12.5). Obligatorias si es Terminado."),
        new("Descripcion avance", false, 50,
            $"Que se hizo; se guarda en cada registro de tiempo (maximo {LimitesCargaMasiva.MaximoCaracteresAvance} caracteres). " +
            $"Si va vacia queda \"{LimitesCargaMasiva.DescripcionAvancePorDefecto}\"."),
    ];

    private sealed record Columna(string Encabezado, bool Obligatoria, double Ancho, string Ayuda);

    private static readonly XLColor Tinta = XLColor.FromArgb(0x1F, 0x3A, 0x5F);
    private static readonly XLColor TintaSuave = XLColor.FromArgb(0x5A, 0x64, 0x72);
    private static readonly XLColor Linea = XLColor.FromArgb(0xD0, 0xD7, 0xDE);

    // ======================= Generacion =======================

    public byte[] GenerarPlantilla(CatalogosCarga catalogos)
    {
        using var libro = new XLWorkbook();
        var instrucciones = libro.Worksheets.Add(HojaInstrucciones);
        var captura = libro.Worksheets.Add(HojaCaptura);
        var hojaCatalogos = libro.Worksheets.Add(HojaCatalogos);

        var rangos = EscribirCatalogos(hojaCatalogos, catalogos);
        EscribirCaptura(captura, rangos);
        EscribirInstrucciones(instrucciones);

        captura.SetTabActive();

        using var flujo = new MemoryStream();
        libro.SaveAs(flujo);
        return flujo.ToArray();
    }

    private sealed record RangosCatalogo(
        IXLRange Proyectos, IXLRange Tipos, IXLRange Prioridades, IXLRange Complejidades,
        IXLRange Usuarios, IXLRange Estatus);

    private static RangosCatalogo EscribirCatalogos(IXLWorksheet hoja, CatalogosCarga c)
    {
        var homonimos = c.Usuarios.GroupBy(u => ValidadorCargaMasiva.Normalizar(u.Nombre))
            .Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet();

        IXLRange Bloque(int columna, string titulo, IReadOnlyList<string> valores, string? tituloAuxiliar = null,
            IReadOnlyList<string>? auxiliares = null)
        {
            Encabezado(hoja.Cell(1, columna), titulo);
            if (tituloAuxiliar is not null)
            {
                Encabezado(hoja.Cell(1, columna + 1), tituloAuxiliar);
            }

            for (var i = 0; i < valores.Count; i++)
            {
                hoja.Cell(i + 2, columna).Value = valores[i];
                if (auxiliares is not null)
                {
                    hoja.Cell(i + 2, columna + 1).Value = auxiliares[i];
                }
            }

            // Las listas necesitan al menos una celda de rango, aunque el catalogo este vacio.
            return hoja.Range(2, columna, Math.Max(valores.Count, 1) + 1, columna);
        }

        var proyectos = Bloque(1, "Proyecto (clave)", c.Proyectos.Select(p => p.Clave).ToList(),
            "Nombre del proyecto", c.Proyectos.Select(p => p.Nombre).ToList());
        var tipos = Bloque(4, "Tipo", c.Tipos.Select(t => t.Nombre).ToList());
        var prioridades = Bloque(6, "Prioridad", c.Prioridades.Select(p => p.Nombre).ToList());
        var complejidades = Bloque(8, "Complejidad", c.Complejidades.Select(x => x.Nombre).ToList());
        var usuarios = Bloque(10, "Asignado",
            c.Usuarios.Select(u => ValidadorCargaMasiva.EtiquetaUsuario(
                u, homonimos.Contains(ValidadorCargaMasiva.Normalizar(u.Nombre)))).ToList(),
            "Correo", c.Usuarios.Select(u => u.Correo ?? string.Empty).ToList());
        var estatus = Bloque(13, "Estatus",
            [ValidadorCargaMasiva.EstatusPendiente, ValidadorCargaMasiva.EstatusTerminado]);

        foreach (var (columna, ancho) in new[] { (1, 16.0), (2, 40.0), (4, 16.0), (6, 14.0), (8, 16.0), (10, 36.0), (11, 34.0), (13, 14.0) })
        {
            hoja.Column(columna).Width = ancho;
        }

        // Hoja de consulta: se protege (sin contrasena) para que nadie la edite por accidente
        // y rompa las listas; quien necesite cambiarla puede quitar la proteccion.
        hoja.Protect();
        hoja.SheetView.FreezeRows(1);

        return new RangosCatalogo(proyectos, tipos, prioridades, complejidades, usuarios, estatus);
    }

    private static void EscribirCaptura(IXLWorksheet hoja, RangosCatalogo rangos)
    {
        for (var i = 0; i < Columnas.Length; i++)
        {
            var celda = hoja.Cell(1, i + 1);
            Encabezado(celda, Columnas[i].Encabezado);
            celda.Style.Fill.BackgroundColor = Columnas[i].Obligatoria ? Tinta : TintaSuave;
            hoja.Column(i + 1).Width = Columnas[i].Ancho;
        }
        hoja.Row(1).Height = 28;
        hoja.SheetView.FreezeRows(1);

        var cuerpo = hoja.Range(2, 1, UltimaFilaFormato, Columnas.Length);
        cuerpo.Style.Border.InsideBorder = XLBorderStyleValues.Hair;
        cuerpo.Style.Border.InsideBorderColor = Linea;
        cuerpo.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        cuerpo.Style.Border.OutsideBorderColor = Linea;
        cuerpo.Style.Alignment.Vertical = XLAlignmentVerticalValues.Top;

        // Columnas de texto en formato Texto: Excel no convierte una clave tipo "1-2" en fecha.
        foreach (var indice in new[] { 1, 2, 3, 4, 5, 6, 7, 8, 12 })
        {
            hoja.Range(2, indice, UltimaFilaFormato, indice).Style.NumberFormat.Format = "@";
        }
        hoja.Range(2, 4, UltimaFilaFormato, 4).Style.Alignment.WrapText = true;
        hoja.Range(2, 12, UltimaFilaFormato, 12).Style.Alignment.WrapText = true;
        hoja.Range(2, 9, UltimaFilaFormato, 10).Style.DateFormat.Format = "dd/mm/yyyy";
        hoja.Range(2, 9, UltimaFilaFormato, 10).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        hoja.Range(2, 11, UltimaFilaFormato, 11).Style.NumberFormat.Format = "0.00";

        Lista(hoja, 1, rangos.Proyectos);
        Lista(hoja, 2, rangos.Tipos);
        Lista(hoja, 5, rangos.Prioridades);
        Lista(hoja, 6, rangos.Complejidades);
        Lista(hoja, 7, rangos.Usuarios);
        Lista(hoja, 8, rangos.Estatus);

        var titulo = hoja.Range(2, 3, UltimaFilaFormato, 3).CreateDataValidation();
        titulo.TextLength.Between(1, LimitesCargaMasiva.MaximoCaracteresTitulo);
        ConfigurarMensajes(titulo, Columnas[2], $"El titulo debe tener entre 1 y {LimitesCargaMasiva.MaximoCaracteresTitulo} caracteres.");

        foreach (var indice in new[] { 9, 10 })
        {
            var fecha = hoja.Range(2, indice, UltimaFilaFormato, indice).CreateDataValidation();
            fecha.Date.GreaterThan(new DateTime(2020, 1, 1));
            ConfigurarMensajes(fecha, Columnas[indice - 1], "Escriba una fecha valida como dd/mm/aaaa (2020 en adelante).");
        }

        var horas = hoja.Range(2, 11, UltimaFilaFormato, 11).CreateDataValidation();
        horas.Decimal.Between(0.02, 2000);
        ConfigurarMensajes(horas, Columnas[10], "Escriba un numero de horas mayor a cero (ej. 8 o 12.5).");

        var avance = hoja.Range(2, 12, UltimaFilaFormato, 12).CreateDataValidation();
        avance.TextLength.Between(0, LimitesCargaMasiva.MaximoCaracteresAvance);
        ConfigurarMensajes(avance, Columnas[11], $"La descripcion del avance admite hasta {LimitesCargaMasiva.MaximoCaracteresAvance} caracteres.");
    }

    private static void Lista(IXLWorksheet hoja, int columna, IXLRange origen)
    {
        var validacion = hoja.Range(2, columna, UltimaFilaFormato, columna).CreateDataValidation();
        validacion.List(origen, true);
        ConfigurarMensajes(validacion, Columnas[columna - 1],
            "Elija un valor de la lista (los valores validos estan en la hoja Catalogos).");
    }

    private static void ConfigurarMensajes(IXLDataValidation validacion, Columna columna, string mensajeError)
    {
        validacion.IgnoreBlanks = true;
        validacion.ShowInputMessage = true;
        validacion.InputTitle = columna.Encabezado + (columna.Obligatoria ? " (obligatorio)" : " (opcional)");
        validacion.InputMessage = columna.Ayuda;
        validacion.ShowErrorMessage = true;
        validacion.ErrorStyle = XLErrorStyle.Stop;
        validacion.ErrorTitle = "Valor no valido";
        validacion.ErrorMessage = mensajeError;
    }

    private static void EscribirInstrucciones(IXLWorksheet hoja)
    {
        hoja.ShowGridLines = false;
        hoja.Column(1).Width = 20;
        hoja.Column(2).Width = 14;
        hoja.Column(3).Width = 90;

        var fila = 1;
        var titulo = hoja.Cell(fila, 1);
        titulo.Value = "Carga de work items desde Excel";
        titulo.Style.Font.Bold = true;
        titulo.Style.Font.FontSize = 18;
        titulo.Style.Font.FontColor = Tinta;
        fila += 2;

        void Parrafo(string texto, bool negrita = false)
        {
            var celda = hoja.Cell(fila, 1);
            celda.Value = texto;
            celda.Style.Font.Bold = negrita;
            if (negrita) celda.Style.Font.FontColor = Tinta;
            fila++;
        }

        Parrafo("Como cargar", negrita: true);
        Parrafo("1. Capture un work item por fila en la hoja WorkItems (hasta " + LimitesCargaMasiva.MaximoFilas + " filas). No cambie los encabezados.");
        Parrafo("2. Use las listas desplegables: los valores salen de la hoja Catalogos y son los vigentes al descargar esta plantilla.");
        Parrafo("3. En GTE, abra Carga de work items, suba el archivo y pulse Validar. Se revisa todo el archivo y se marca cada fila con error.");
        Parrafo("4. Cuando no quede ningun error, pulse Importar. La carga es de todo o nada: si una fila falla, no se crea ninguna.");
        fila++;

        Parrafo("Columnas", negrita: true);
        Encabezado(hoja.Cell(fila, 1), "Columna");
        Encabezado(hoja.Cell(fila, 2), "Obligatoria");
        Encabezado(hoja.Cell(fila, 3), "Que capturar");
        fila++;
        foreach (var columna in Columnas)
        {
            hoja.Cell(fila, 1).Value = columna.Encabezado;
            hoja.Cell(fila, 2).Value = columna.Obligatoria ? "Si" : "No";
            hoja.Cell(fila, 3).Value = columna.Ayuda;
            hoja.Cell(fila, 1).Style.Font.Bold = true;
            fila++;
        }
        fila++;

        Parrafo("Reglas que se validan", negrita: true);
        Parrafo("- La carga es para trabajo YA realizado: el estatus solo puede ser Pendiente o Terminado y las fechas no pueden ser futuras.");
        Parrafo("- Terminado exige Fecha fin y Horas. Pendiente no los exige: Fecha fin va vacia y las Horas son opcionales.");
        Parrafo("- Las horas se registran a nombre de la persona asignada, repartidas por dia habil (lunes a viernes) entre la fecha de inicio y la de fin");
        Parrafo("  (o hasta hoy si no trae fecha fin). Maximo 24 horas por dia y 366 dias por fila.");
        Parrafo("- No se cargan dos filas iguales (mismo proyecto, titulo, persona y fecha de inicio), ni una que ya exista en GTE: sirve para no duplicar al reintentar.");
        Parrafo("- Si la persona no tiene nivel capturado o no hay matriz de presupuesto, el work item se crea sin presupuesto de minutos.");
        Parrafo("- No use formulas: pegue valores. Un archivo con formulas se rechaza.");
        fila++;

        Parrafo("Ejemplo de una fila", negrita: true);
        var ejemplo = new[] { "PROY01", "Tarea", "Ajuste del reporte mensual", "", "Media", "", "Nombre Apellido", "Terminado", "03/11/2026", "05/11/2026", "12.5", "Se ajustaron los filtros y se valido con el usuario" };
        var textoEjemplo = string.Join("  |  ", Columnas.Select((c, i) => $"{c.Encabezado}: {(ejemplo[i].Length == 0 ? "(vacio)" : ejemplo[i])}"));
        hoja.Cell(fila, 1).Value = textoEjemplo;
        hoja.Cell(fila, 1).Style.Font.Italic = true;
        hoja.Cell(fila, 1).Style.Font.FontColor = TintaSuave;
        fila += 2;

        var nota = hoja.Cell(fila, 1);
        nota.Value = $"Plantilla generada el {DateTime.Now:dd/MM/yyyy HH:mm}. Si pasa tiempo, descargue una nueva para tener los catalogos al dia.";
        nota.Style.Font.FontSize = 9;
        nota.Style.Font.FontColor = TintaSuave;
    }

    private static void Encabezado(IXLCell celda, string texto)
    {
        celda.Value = texto;
        celda.Style.Font.Bold = true;
        celda.Style.Font.FontColor = XLColor.White;
        celda.Style.Fill.BackgroundColor = Tinta;
        celda.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        celda.Style.Alignment.WrapText = true;
    }

    // ======================= Lectura =======================

    public LecturaCarga Leer(byte[] contenido)
    {
        // Un .xlsx es un zip: debe empezar con "PK". Se descarta antes de intentar abrirlo
        // cualquier otro formato (.xls, .csv renombrado, ejecutables...).
        if (contenido.Length < 4 || contenido[0] != 0x50 || contenido[1] != 0x4B)
        {
            return Error("El archivo no es un libro de Excel (.xlsx). Descargue la plantilla y capture sobre ella.");
        }

        try
        {
            using var flujo = new MemoryStream(contenido, writable: false);
            using var libro = new XLWorkbook(flujo);

            if (!libro.TryGetWorksheet(HojaCaptura, out var hoja))
            {
                return Error($"No se encontro la hoja \"{HojaCaptura}\". Use la plantilla descargada de GTE sin renombrar sus hojas.");
            }

            for (var i = 0; i < Columnas.Length; i++)
            {
                var encontrado = hoja.Cell(1, i + 1).GetString().Trim();
                if (!string.Equals(encontrado, Columnas[i].Encabezado, StringComparison.OrdinalIgnoreCase))
                {
                    return Error($"El encabezado de la columna {i + 1} debe ser \"{Columnas[i].Encabezado}\" " +
                                 $"(trae \"{encontrado}\"). No cambie ni mueva los encabezados de la plantilla.");
                }
            }

            var ultima = hoja.LastRowUsed(XLCellsUsedOptions.Contents)?.RowNumber() ?? 1;
            if (ultima > MaximoFilasRecorridas)
            {
                return Error("La hoja WorkItems tiene contenido muy abajo (despues de la fila " + MaximoFilasRecorridas +
                             "). Borre las filas sobrantes o copie los datos a una plantilla nueva.");
            }

            var filas = new List<FilaCargaCruda>();
            var errores = new List<string>();

            for (var numero = 2; numero <= ultima; numero++)
            {
                if (Enumerable.Range(1, Columnas.Length).All(c => hoja.Cell(numero, c).IsEmpty(XLCellsUsedOptions.Contents)))
                {
                    continue;
                }

                var conFormula = Enumerable.Range(1, Columnas.Length).Any(c => hoja.Cell(numero, c).HasFormula);
                if (conFormula)
                {
                    errores.Add($"Fila {numero}: contiene una formula. Pegue solo valores (Pegado especial > Valores).");
                    continue;
                }

                if (filas.Count >= LimitesCargaMasiva.MaximoFilas)
                {
                    errores.Add($"El archivo trae mas de {LimitesCargaMasiva.MaximoFilas} filas con datos. Divida la carga en varios archivos.");
                    break;
                }

                filas.Add(LeerFila(hoja, numero));
            }

            if (errores.Count == 0 && filas.Count == 0)
            {
                errores.Add("La hoja WorkItems no tiene filas con datos.");
            }

            // Un archivo con formulas es peligroso o ambiguo: se rechaza completo, no por fila.
            return errores.Count > 0 ? new LecturaCarga([], errores.Take(10).ToList()) : new LecturaCarga(filas, []);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Zip danado, XML invalido, libro protegido con contrasena...
            return Error("No se pudo leer el archivo de Excel (esta danado, protegido con contrasena o no es un .xlsx valido).");
        }
    }

    private static FilaCargaCruda LeerFila(IXLWorksheet hoja, int fila)
    {
        var (inicio, inicioOriginal) = LeerFecha(hoja.Cell(fila, 9));
        var (fin, finOriginal) = LeerFecha(hoja.Cell(fila, 10));
        var (horas, horasOriginal) = LeerNumero(hoja.Cell(fila, 11));

        return new FilaCargaCruda(
            fila,
            Texto(hoja.Cell(fila, 1)), Texto(hoja.Cell(fila, 2)), Texto(hoja.Cell(fila, 3)),
            Texto(hoja.Cell(fila, 4)), Texto(hoja.Cell(fila, 5)), Texto(hoja.Cell(fila, 6)),
            Texto(hoja.Cell(fila, 7)), Texto(hoja.Cell(fila, 8)),
            inicio, inicioOriginal, fin, finOriginal, horas, horasOriginal,
            Texto(hoja.Cell(fila, 12)));
    }

    private static string? Texto(IXLCell celda)
    {
        var texto = celda.GetString().Trim();
        return texto.Length == 0 ? null : texto;
    }

    private static readonly string[] FormatosFecha =
        ["d/M/yyyy", "dd/MM/yyyy", "yyyy-MM-dd", "d-M-yyyy", "dd-MM-yyyy", "d/M/yy"];

    private static (DateTime? Valor, string? Original) LeerFecha(IXLCell celda)
    {
        if (celda.IsEmpty(XLCellsUsedOptions.Contents))
        {
            return (null, null);
        }

        if (celda.DataType == XLDataType.DateTime)
        {
            return (celda.GetDateTime(), celda.GetString());
        }

        if (celda.DataType == XLDataType.Number)
        {
            // Numero suelto: solo es fecha si cae en un rango de serie plausible (2000-2100).
            var serie = celda.GetDouble();
            return serie is >= 36526 and <= 73415
                ? (DateTime.FromOADate(serie), celda.GetString())
                : (null, celda.GetString());
        }

        var texto = celda.GetString().Trim();
        return DateTime.TryParseExact(texto, FormatosFecha, CultureInfo.InvariantCulture, DateTimeStyles.None, out var fecha)
            ? (fecha, texto)
            : (null, texto);
    }

    private static (decimal? Valor, string? Original) LeerNumero(IXLCell celda)
    {
        if (celda.IsEmpty(XLCellsUsedOptions.Contents))
        {
            return (null, null);
        }

        if (celda.DataType == XLDataType.Number)
        {
            var valor = celda.GetDouble();
            return double.IsFinite(valor) && Math.Abs(valor) < 1_000_000
                ? ((decimal)valor, celda.GetString())
                : (null, celda.GetString());
        }

        var texto = celda.GetString().Trim();
        // "12,5" y "12.5" valen lo mismo; con ambos separadores ("1,250.5") se deja el punto como decimal.
        var normalizado = texto.Contains('.') ? texto.Replace(",", string.Empty) : texto.Replace(',', '.');
        return decimal.TryParse(normalizado, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var numero)
            ? (numero, texto)
            : (null, texto);
    }

    private static LecturaCarga Error(string mensaje) => new([], [mensaje]);
}

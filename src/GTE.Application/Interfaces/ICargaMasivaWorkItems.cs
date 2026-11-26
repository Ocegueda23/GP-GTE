using GTE.Domain.WorkItems;

namespace GTE.Application.Interfaces;

/// <summary>Fila tal como vino en el Excel, sin interpretar (la validacion decide que significa).</summary>
public record FilaCargaCruda(
    int NumeroFila,
    string? Proyecto,
    string? Tipo,
    string? Titulo,
    string? Descripcion,
    string? Prioridad,
    string? Complejidad,
    string? Asignado,
    string? Estatus,
    DateTime? FechaInicio,
    string? FechaInicioOriginal,
    DateTime? FechaFin,
    string? FechaFinOriginal,
    decimal? Horas,
    string? HorasOriginal,
    string? DescripcionAvance = null);

/// <summary>Resultado de leer el libro: filas con contenido y errores que impiden siquiera validar.</summary>
public record LecturaCarga(IReadOnlyList<FilaCargaCruda> Filas, IReadOnlyList<string> Errores);

public record ProyectoCarga(int IdProyecto, string Clave, string Nombre);

public record ElementoCatalogoCarga(int Id, string Nombre);

public record UsuarioCarga(int IdUsuario, string Nombre, string? Correo, int? IdNivel);

/// <summary>Work item activo que ya existe: sirve para no cargar dos veces el mismo archivo.</summary>
public record ExistenteCarga(int IdProyecto, string TituloNormalizado, int IdAsignado, DateOnly FechaInicio);

/// <summary>Catalogos que se ofrecen en la plantilla y contra los que se valida.</summary>
public record CatalogosCarga(
    IReadOnlyList<ProyectoCarga> Proyectos,
    IReadOnlyList<ElementoCatalogoCarga> Tipos,
    IReadOnlyList<ElementoCatalogoCarga> Prioridades,
    IReadOnlyList<ElementoCatalogoCarga> Complejidades,
    IReadOnlyList<UsuarioCarga> Usuarios);

/// <summary>Catalogos mas las reglas que dependen de datos vivos (presupuesto, en proceso, duplicados).</summary>
public record ContextoValidacionCarga(
    CatalogosCarga Catalogos,
    IReadOnlyDictionary<(int IdComplejidad, int IdNivel), PresupuestoMatriz> Matriz,
    IReadOnlySet<int> UsuariosConItemEnProceso,
    IReadOnlyList<ExistenteCarga> Existentes);

/// <summary>Genera la plantilla descargable y lee el libro que el usuario sube.</summary>
public interface IPlantillaCargaWorkItems
{
    byte[] GenerarPlantilla(CatalogosCarga catalogos);

    /// <summary>
    /// Lee la hoja de captura. No lanza por contenido malo: lo reporta en
    /// <see cref="LecturaCarga.Errores"/> (archivo ilegible, encabezados cambiados, formulas,
    /// demasiadas filas...).
    /// </summary>
    LecturaCarga Leer(byte[] contenido);
}

public interface ICargaMasivaQueryService
{
    /// <summary>Solo lo que esta activo y admite elementos nuevos (proyectos no cerrados ni cancelados).</summary>
    Task<CatalogosCarga> ObtenerCatalogosAsync(CancellationToken cancellationToken = default);

    /// <param name="desde">Fecha de inicio minima del archivo (acota la busqueda de duplicados).</param>
    /// <param name="hasta">Fecha de inicio maxima del archivo.</param>
    Task<ContextoValidacionCarga> ObtenerContextoAsync(
        DateOnly desde, DateOnly hasta, CancellationToken cancellationToken = default);
}

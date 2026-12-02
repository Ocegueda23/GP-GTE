namespace GTE.Domain.WorkItems;

/// <summary>Limites de la carga masiva de work items desde Excel.</summary>
public static class LimitesCargaMasiva
{
    public const int MaximoFilas = 500;

    public const int TamanoMaximoBytes = 5 * 1024 * 1024;

    public const int MaximoCaracteresTitulo = 200;

    public const int MaximoCaracteresDescripcion = 4000;

    /// <summary>Mismo tope que la descripcion del registro de tiempo manual (RegistrarTiempoValidator).</summary>
    public const int MaximoCaracteresAvance = 500;

    /// <summary>Texto del registro de tiempo cuando la fila no trae descripcion del avance.</summary>
    public const string DescripcionAvancePorDefecto = "Carga masiva";

    /// <summary>Mismo tope diario que el registro de tiempo manual (RegistrarTiempoValidator).</summary>
    public const int MaximoMinutosPorDia = 1440;
}

/// <summary>Un registro de tiempo (un dia) que se crea junto con el work item cargado.</summary>
public record RegistroTiempoCarga(DateOnly Fecha, int Minutos);

/// <summary>
/// Work item ya validado y listo para escribirse. El estatus final solo puede ser En Proceso
/// o Terminado (la carga es para trabajo que ya se hizo); las fechas son las reales del
/// trabajo y el tiempo ya viene repartido por dia.
/// </summary>
public record WorkItemCargaPlan(
    int NumeroFila,
    string Folio,
    int IdTipoWorkItem,
    int IdProyecto,
    string Titulo,
    string? DescripcionHtml,
    int IdPrioridad,
    int? IdComplejidad,
    int IdAsignado,
    int IdEstatusFinal,
    DateTime FechaInicio,
    DateTime? FechaFin,
    decimal? PuntosHistoria,
    int? MinutosPresupuesto,
    IReadOnlyList<RegistroTiempoCarga> Tiempos,
    string DescripcionAvance);

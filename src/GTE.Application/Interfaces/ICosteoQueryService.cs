using GTE.Application.DTOs.Responses.Costeo;

namespace GTE.Application.Interfaces;

public interface ICosteoQueryService
{
    Task<IReadOnlyList<TarifaNivelResponse>> ObtenerTarifasAsync(CancellationToken cancellationToken = default);
    Task<TarifaNivelResponse?> ObtenerTarifaAsync(int idTarifaNivel, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PresupuestoProyectoResponse>> ObtenerPresupuestosAsync(int idProyecto, CancellationToken cancellationToken = default);
    Task<PresupuestoProyectoResponse?> ObtenerPresupuestoAsync(int idPresupuestoProyecto, CancellationToken cancellationToken = default);

    /// <summary>Costo real (tblRegistroTiempo x tarifa vigente) vs presupuesto autorizado de un proyecto/anio.</summary>
    Task<CostoProyectoResponse> ObtenerCostoProyectoAsync(int idProyecto, int anio, CancellationToken cancellationToken = default);

    /// <summary>
    /// Costo del tiempo registrado en un rango de fechas, agrupado por "proyecto", "sprint",
    /// "release" o "ingeniero" y filtrable por cualquiera de las cuatro dimensiones.
    /// </summary>
    Task<CostoConsultaResponse> ObtenerCostoConsultaAsync(
        string agruparPor, DateOnly desde, DateOnly hasta, int? idProyecto, int? idSprint, int? idRelease,
        int? idUsuario, CancellationToken cancellationToken = default);
}

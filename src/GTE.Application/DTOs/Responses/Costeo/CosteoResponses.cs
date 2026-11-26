namespace GTE.Application.DTOs.Responses.Costeo;

public class TarifaNivelResponse
{
    public int IdTarifaNivel { get; set; }
    public int IdNivel { get; set; }
    public string Nivel { get; set; } = string.Empty;
    public decimal CostoHora { get; set; }
    public DateOnly VigenciaDesde { get; set; }
}

public class PresupuestoProyectoResponse
{
    public int IdPresupuestoProyecto { get; set; }
    public int IdProyecto { get; set; }
    public string Proyecto { get; set; } = string.Empty;
    public int Anio { get; set; }
    public decimal MontoAutorizado { get; set; }
    public decimal HorasAutorizadas { get; set; }
}

/// <summary>Costo real agregado de un usuario dentro de un proyecto/anio.</summary>
public class CostoUsuarioResponse
{
    public int IdUsuario { get; set; }
    public string Usuario { get; set; } = string.Empty;
    public decimal Minutos { get; set; }
    public decimal Horas { get; set; }
    public decimal Costo { get; set; }
}

/// <summary>Una fila de la consulta de costo: el valor de la dimension elegida y su costo.</summary>
public class CostoConsultaFilaResponse
{
    /// <summary>Id de la dimension (proyecto, sprint, release o usuario); nulo en "Sin sprint" / "Sin release".</summary>
    public int? Id { get; set; }

    /// <summary>Folio del sprint o del release (solo en esas dos agrupaciones); nulo si no tiene.</summary>
    public string? Folio { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public decimal Horas { get; set; }
    public decimal Costo { get; set; }
    public int Items { get; set; }
    public decimal PorcentajeDelCosto { get; set; }

    /// <summary>Minutos de usuarios sin nivel o nivel sin tarifa vigente (cuestan 0 en la vista).</summary>
    public int MinutosSinTarifa { get; set; }
}

/// <summary>
/// Costo del tiempo registrado (tblRegistroTiempo x tarifa vigente) en un rango de fechas,
/// agrupado por proyecto, sprint, release o ingeniero. Es costo exacto, solo de lo registrado.
/// </summary>
public class CostoConsultaResponse
{
    public DateOnly Desde { get; set; }
    public DateOnly Hasta { get; set; }
    public string AgruparPor { get; set; } = string.Empty;
    public decimal Horas { get; set; }
    public decimal Costo { get; set; }
    public int MinutosSinTarifa { get; set; }
    public IReadOnlyList<CostoConsultaFilaResponse> Filas { get; set; } = [];
}

/// <summary>Reporte de costo real vs presupuesto de un proyecto en un anio.</summary>
public class CostoProyectoResponse
{
    public int IdProyecto { get; set; }
    public string Proyecto { get; set; } = string.Empty;
    public int Anio { get; set; }
    public decimal MontoAutorizado { get; set; }
    public decimal HorasAutorizadas { get; set; }
    public decimal HorasReales { get; set; }
    public decimal CostoReal { get; set; }
    public IReadOnlyList<CostoUsuarioResponse> DetallePorUsuario { get; set; } = [];
}

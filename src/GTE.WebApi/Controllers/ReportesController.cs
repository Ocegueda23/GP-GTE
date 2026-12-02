using GTE.Application.Common;
using GTE.Application.DTOs.Responses.Reportes;
using GTE.Application.Interfaces;
using GTE.Application.Reportes.Queries;
using GTE.Domain.Reportes;
using GTE.WebApi.Models;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace GTE.WebApi.Controllers;

/// <summary>
/// Catalogo de reportes R01-R18 (Doctos/GTE-DocumentoMaestro.md seccion 13): lectura, sin
/// comandos de escritura. Permisos: RPT.Ver (general), RPT.Costos (R08/R09), RPT.Auditoria
/// (R14), RPT.Actividad (reporte previo de actividad diaria). Cada reporte tiene su
/// endpoint de exportacion a Excel gemelo bajo "/exportar" (ClosedXML, mismos filtros).
/// </summary>
[ApiController]
[Route("api/v1/reportes")]
public class ReportesController(IMediator mediator, IExportadorExcel exportador) : ControllerBase
{
    private const string TipoContenidoXlsx = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    [HttpGet("actividad-usuario")]
    public async Task<ActionResult<ApiResponse<ActividadUsuarioResponse>>> ObtenerActividadUsuario(
        [FromQuery] int idUsuario, [FromQuery] DateOnly fechaInicio, [FromQuery] DateOnly fechaFin,
        CancellationToken cancellationToken)
    {
        var resultado = await mediator.Send(
            new ObtenerActividadUsuarioQuery(idUsuario, fechaInicio, fechaFin), cancellationToken);
        return Ok(ApiResponse<ActividadUsuarioResponse>.Exito(resultado));
    }

    // ---------- R01 Productividad ----------
    [HttpGet("productividad")]
    public async Task<ActionResult<ApiResponse<ProductividadReporteResponse>>> ObtenerProductividad(
        [FromQuery] DateOnly desde, [FromQuery] DateOnly hasta, [FromQuery] int? idProyecto, [FromQuery] int? idEquipo,
        CancellationToken cancellationToken)
    {
        var resultado = await mediator.Send(new ObtenerProductividadQuery(desde, hasta, idProyecto, idEquipo), cancellationToken);
        return Ok(ApiResponse<ProductividadReporteResponse>.Exito(resultado));
    }

    [HttpGet("productividad/exportar")]
    public async Task<IActionResult> ExportarProductividad(
        [FromQuery] DateOnly desde, [FromQuery] DateOnly hasta, [FromQuery] int? idProyecto, [FromQuery] int? idEquipo,
        CancellationToken cancellationToken)
    {
        var r = await mediator.Send(new ObtenerProductividadQuery(desde, hasta, idProyecto, idEquipo), cancellationToken);
        var encabezados = new[] { "Usuario", "Items terminados", "Puntos", "% a tiempo", "Eficiencia %" };
        var filas = r.Personas.Select(p => (IReadOnlyList<object?>)
            [p.Usuario, p.ItemsTerminados, p.PuntosTotales, p.PorcentajeATiempo, p.EficienciaPorcentaje]).ToList();
        return ArchivoExcel("Productividad", encabezados, filas);
    }

    // ---------- R02 Horas registradas ----------
    [HttpGet("horas-registradas")]
    public async Task<ActionResult<ApiResponse<HorasRegistradasReporteResponse>>> ObtenerHorasRegistradas(
        [FromQuery] DateOnly desde, [FromQuery] DateOnly hasta, [FromQuery] int? idEquipo, CancellationToken cancellationToken)
    {
        var resultado = await mediator.Send(new ObtenerHorasRegistradasQuery(desde, hasta, idEquipo), cancellationToken);
        return Ok(ApiResponse<HorasRegistradasReporteResponse>.Exito(resultado));
    }

    [HttpGet("horas-registradas/exportar")]
    public async Task<IActionResult> ExportarHorasRegistradas(
        [FromQuery] DateOnly desde, [FromQuery] DateOnly hasta, [FromQuery] int? idEquipo, CancellationToken cancellationToken)
    {
        var r = await mediator.Send(new ObtenerHorasRegistradasQuery(desde, hasta, idEquipo), cancellationToken);
        var encabezados = new[] { "Usuario", "Fecha", "Minutos", "Ausencia" };
        var filas = r.Usuarios.SelectMany(u => u.Dias.Select(d => (IReadOnlyList<object?>)
            [u.Usuario, d.Fecha, d.Minutos, d.EsAusencia ? "Si" : "No"])).ToList();
        return ArchivoExcel("HorasRegistradas", encabezados, filas);
    }

    // ---------- R03 Retrabajo ----------
    [HttpGet("retrabajo")]
    public async Task<ActionResult<ApiResponse<RetrabajoReporteResponse>>> ObtenerRetrabajo(
        [FromQuery] DateOnly desde, [FromQuery] DateOnly hasta, [FromQuery] int? idProyecto, CancellationToken cancellationToken)
    {
        var resultado = await mediator.Send(new ObtenerRetrabajoQuery(desde, hasta, idProyecto), cancellationToken);
        return Ok(ApiResponse<RetrabajoReporteResponse>.Exito(resultado));
    }

    [HttpGet("retrabajo/exportar")]
    public async Task<IActionResult> ExportarRetrabajo(
        [FromQuery] DateOnly desde, [FromQuery] DateOnly hasta, [FromQuery] int? idProyecto, CancellationToken cancellationToken)
    {
        var r = await mediator.Send(new ObtenerRetrabajoQuery(desde, hasta, idProyecto), cancellationToken);
        var encabezados = new[] { "Usuario", "Proyecto", "Minutos correccion", "Minutos totales", "% retrabajo" };
        var filas = r.Detalle.Select(d => (IReadOnlyList<object?>)
            [d.Usuario, d.Proyecto, d.MinutosCorreccion, d.MinutosTotales, d.Porcentaje]).ToList();
        return ArchivoExcel("Retrabajo", encabezados, filas);
    }

    // ---------- R04 Bugs y defectos ----------
    [HttpGet("bugs-defectos")]
    public async Task<ActionResult<ApiResponse<BugsDefectosReporteResponse>>> ObtenerBugsDefectos(
        [FromQuery] DateOnly desde, [FromQuery] DateOnly hasta, [FromQuery] int? idProyecto, CancellationToken cancellationToken)
    {
        var resultado = await mediator.Send(new ObtenerBugsDefectosQuery(desde, hasta, idProyecto), cancellationToken);
        return Ok(ApiResponse<BugsDefectosReporteResponse>.Exito(resultado));
    }

    [HttpGet("bugs-defectos/exportar")]
    public async Task<IActionResult> ExportarBugsDefectos(
        [FromQuery] DateOnly desde, [FromQuery] DateOnly hasta, [FromQuery] int? idProyecto, CancellationToken cancellationToken)
    {
        var r = await mediator.Send(new ObtenerBugsDefectosQuery(desde, hasta, idProyecto), cancellationToken);
        var encabezados = new[] { "Proyecto", "Total bugs", "Total items", "Densidad %", "Aging promedio (dias)", "Escapados", "Tasa escape %" };
        var filas = r.Proyectos.Select(p => (IReadOnlyList<object?>)
            [p.Proyecto, p.TotalBugs, p.TotalItems, p.DensidadPorcentaje, p.AgingPromedioDias, p.Escapados, p.TasaEscapePorcentaje]).ToList();
        return ArchivoExcel("BugsDefectos", encabezados, filas);
    }

    // ---------- R05 Releases ----------
    [HttpGet("releases")]
    public async Task<ActionResult<ApiResponse<ReleasesReporteResponse>>> ObtenerReleasesReporte(
        [FromQuery] DateOnly desde, [FromQuery] DateOnly hasta, [FromQuery] int? idProyecto, CancellationToken cancellationToken)
    {
        var resultado = await mediator.Send(new ObtenerReleasesReporteQuery(desde, hasta, idProyecto), cancellationToken);
        return Ok(ApiResponse<ReleasesReporteResponse>.Exito(resultado));
    }

    [HttpGet("releases/exportar")]
    public async Task<IActionResult> ExportarReleasesReporte(
        [FromQuery] DateOnly desde, [FromQuery] DateOnly hasta, [FromQuery] int? idProyecto, CancellationToken cancellationToken)
    {
        var r = await mediator.Send(new ObtenerReleasesReporteQuery(desde, hasta, idProyecto), cancellationToken);
        var encabezados = new[] { "Version", "Folio", "Proyecto", "Fecha liberacion", "Dias aprobacion", "Items incluidos" };
        var filas = r.Releases.Select(x => (IReadOnlyList<object?>)
            [x.Version, x.Folio, x.Proyecto, x.FechaLiberacion, x.DiasAprobacion, x.ItemsIncluidos]).ToList();
        return ArchivoExcel("Releases", encabezados, filas);
    }

    // ---------- R18 Costo por release (RPT.Costos) ----------
    [HttpGet("costo-releases")]
    public async Task<ActionResult<ApiResponse<CostoReleasesReporteResponse>>> ObtenerCostoReleases(
        [FromQuery] DateOnly desde, [FromQuery] DateOnly hasta, [FromQuery] int? idProyecto, CancellationToken cancellationToken)
    {
        var resultado = await mediator.Send(new ObtenerCostoReleasesQuery(desde, hasta, idProyecto), cancellationToken);
        return Ok(ApiResponse<CostoReleasesReporteResponse>.Exito(resultado));
    }

    [HttpGet("costo-releases/exportar")]
    public async Task<IActionResult> ExportarCostoReleases(
        [FromQuery] DateOnly desde, [FromQuery] DateOnly hasta, [FromQuery] int? idProyecto, CancellationToken cancellationToken)
    {
        var r = await mediator.Send(new ObtenerCostoReleasesQuery(desde, hasta, idProyecto), cancellationToken);
        var encabezados = new[]
        {
            "Version", "Folio", "Proyecto", "Estatus", "Fecha liberacion", "Items", "Horas presupuesto",
            "Horas registradas", "Costo registrado", "Horas en proceso", "Costo en proceso",
            "Costo total", "Items costo estimado", "Horas sin tarifa",
        };
        var filas = r.Releases.Select(x => (IReadOnlyList<object?>)
        [
            x.Version, x.Folio, x.Proyecto, x.Estatus, x.FechaLiberacion, x.ItemsIncluidos,
            AHoras(x.MinutosPresupuesto), AHoras(x.MinutosRegistrados), x.CostoRegistrado,
            AHoras(x.MinutosEnProceso), x.CostoEnProceso, x.CostoTotal, x.ItemsCostoEstimado,
            AHoras(x.MinutosSinTarifa),
        ]).ToList();
        return ArchivoExcel("CostoReleases", encabezados, filas);
    }

    // ---------- R06 Riesgos ----------
    [HttpGet("riesgos")]
    public async Task<ActionResult<ApiResponse<RiesgosReporteResponse>>> ObtenerRiesgosReporte(
        [FromQuery] int? idProyecto, CancellationToken cancellationToken)
    {
        var resultado = await mediator.Send(new ObtenerRiesgosReporteQuery(idProyecto), cancellationToken);
        return Ok(ApiResponse<RiesgosReporteResponse>.Exito(resultado));
    }

    [HttpGet("riesgos/exportar")]
    public async Task<IActionResult> ExportarRiesgosReporte([FromQuery] int? idProyecto, CancellationToken cancellationToken)
    {
        var r = await mediator.Send(new ObtenerRiesgosReporteQuery(idProyecto), cancellationToken);
        var encabezados = new[] { "Proyecto", "Descripcion", "Probabilidad", "Impacto", "Exposicion", "Estatus" };
        var filas = r.Riesgos.Select(x => (IReadOnlyList<object?>)
            [x.Proyecto, x.Descripcion, x.Probabilidad, x.Impacto, x.Exposicion, x.Estatus]).ToList();
        return ArchivoExcel("Riesgos", encabezados, filas);
    }

    // ---------- R07 Solicitantes ----------
    [HttpGet("solicitantes")]
    public async Task<ActionResult<ApiResponse<SolicitantesReporteResponse>>> ObtenerSolicitantesReporte(
        [FromQuery] DateOnly desde, [FromQuery] DateOnly hasta, CancellationToken cancellationToken)
    {
        var resultado = await mediator.Send(new ObtenerSolicitantesReporteQuery(desde, hasta), cancellationToken);
        return Ok(ApiResponse<SolicitantesReporteResponse>.Exito(resultado));
    }

    [HttpGet("solicitantes/exportar")]
    public async Task<IActionResult> ExportarSolicitantesReporte(
        [FromQuery] DateOnly desde, [FromQuery] DateOnly hasta, CancellationToken cancellationToken)
    {
        var r = await mediator.Send(new ObtenerSolicitantesReporteQuery(desde, hasta), cancellationToken);
        var encabezados = new[] { "Area", "Total solicitudes", "Triage promedio (dias)", "Entrega promedio (dias)" };
        var filas = r.PorArea.Select(x => (IReadOnlyList<object?>)
            [x.Area, x.TotalSolicitudes, x.TiempoTriagePromedioDias, x.TiempoEntregaPromedioDias]).ToList();
        return ArchivoExcel("Solicitantes", encabezados, filas);
    }

    // ---------- R08 Costos ----------
    [HttpGet("costos")]
    public async Task<ActionResult<ApiResponse<CostosReporteResponse>>> ObtenerCostosReporte(
        [FromQuery] int anio, [FromQuery] int? idProyecto, CancellationToken cancellationToken)
    {
        var resultado = await mediator.Send(new ObtenerCostosReporteQuery(anio, idProyecto), cancellationToken);
        return Ok(ApiResponse<CostosReporteResponse>.Exito(resultado));
    }

    [HttpGet("costos/exportar")]
    public async Task<IActionResult> ExportarCostosReporte(
        [FromQuery] int anio, [FromQuery] int? idProyecto, CancellationToken cancellationToken)
    {
        var r = await mediator.Send(new ObtenerCostosReporteQuery(anio, idProyecto), cancellationToken);
        var encabezados = new[] { "Proyecto", "Mes", "Horas reales", "Costo real" };
        var filas = r.PorProyectoMes.Select(x => (IReadOnlyList<object?>)
            [x.Proyecto, x.Mes, x.HorasReales, x.CostoReal]).ToList();
        return ArchivoExcel("Costos", encabezados, filas);
    }

    // ---------- R09 Rentabilidad ----------
    [HttpGet("rentabilidad")]
    public async Task<ActionResult<ApiResponse<RentabilidadReporteResponse>>> ObtenerRentabilidadReporte(
        [FromQuery] int anio, CancellationToken cancellationToken)
    {
        var resultado = await mediator.Send(new ObtenerRentabilidadReporteQuery(anio), cancellationToken);
        return Ok(ApiResponse<RentabilidadReporteResponse>.Exito(resultado));
    }

    [HttpGet("rentabilidad/exportar")]
    public async Task<IActionResult> ExportarRentabilidadReporte([FromQuery] int anio, CancellationToken cancellationToken)
    {
        var r = await mediator.Send(new ObtenerRentabilidadReporteQuery(anio), cancellationToken);
        var encabezados = new[] { "Proyecto", "Presupuesto autorizado", "Costo real", "% consumido", "Semaforo" };
        var filas = r.Proyectos.Select(x => (IReadOnlyList<object?>)
            [x.Proyecto, x.MontoAutorizado, x.CostoReal, x.PorcentajeConsumido, x.Semaforo]).ToList();
        return ArchivoExcel("Rentabilidad", encabezados, filas);
    }

    // ---------- R10 SLA ----------
    [HttpGet("sla")]
    public async Task<ActionResult<ApiResponse<SlaReporteResponse>>> ObtenerSlaReporte(
        [FromQuery] DateOnly desde, [FromQuery] DateOnly hasta, CancellationToken cancellationToken)
    {
        var resultado = await mediator.Send(new ObtenerSlaReporteQuery(desde, hasta), cancellationToken);
        return Ok(ApiResponse<SlaReporteResponse>.Exito(resultado));
    }

    [HttpGet("sla/exportar")]
    public async Task<IActionResult> ExportarSlaReporte(
        [FromQuery] DateOnly desde, [FromQuery] DateOnly hasta, CancellationToken cancellationToken)
    {
        var r = await mediator.Send(new ObtenerSlaReporteQuery(desde, hasta), cancellationToken);
        var encabezados = new[] { "Agente", "Total tickets", "Dentro de SLA", "% cumplimiento", "Incumplimientos" };
        var filas = r.PorAgente.Select(x => (IReadOnlyList<object?>)
            [x.Usuario, x.TotalTickets, x.DentroSla, x.CumplimientoPorcentaje, x.Incumplimientos]).ToList();
        return ArchivoExcel("SLA", encabezados, filas);
    }

    // ---------- R11 KPIs / DORA ----------
    [HttpGet("kpis-historicos")]
    public async Task<ActionResult<ApiResponse<KpisHistoricosReporteResponse>>> ObtenerKpisHistoricosReporte(
        [FromQuery] int anio, [FromQuery] int? anioComparativo, CancellationToken cancellationToken)
    {
        var resultado = await mediator.Send(new ObtenerKpisHistoricosQuery(anio, anioComparativo), cancellationToken);
        return Ok(ApiResponse<KpisHistoricosReporteResponse>.Exito(resultado));
    }

    // ---------- R12 Carga de trabajo ----------
    [HttpGet("carga-trabajo")]
    public async Task<ActionResult<ApiResponse<CargaTrabajoReporteResponse>>> ObtenerCargaTrabajoReporte(
        [FromQuery] int? idEquipo, CancellationToken cancellationToken)
    {
        var resultado = await mediator.Send(new ObtenerCargaTrabajoReporteQuery(idEquipo), cancellationToken);
        return Ok(ApiResponse<CargaTrabajoReporteResponse>.Exito(resultado));
    }

    [HttpGet("carga-trabajo/exportar")]
    public async Task<IActionResult> ExportarCargaTrabajoReporte([FromQuery] int? idEquipo, CancellationToken cancellationToken)
    {
        var r = await mediator.Send(new ObtenerCargaTrabajoReporteQuery(idEquipo), cancellationToken);
        var encabezados = new[] { "Usuario", "WIP", "% ocupacion" };
        var filas = r.Personas.Select(x => (IReadOnlyList<object?>)
            [x.Usuario, x.Wip, x.PorcentajeOcupacion]).ToList();
        return ArchivoExcel("CargaTrabajo", encabezados, filas);
    }

    // ---------- R13 Flujo (CFD) ----------
    [HttpGet("flujo")]
    public async Task<ActionResult<ApiResponse<FlujoReporteResponse>>> ObtenerFlujoReporte(
        [FromQuery] DateOnly desde, [FromQuery] DateOnly hasta, [FromQuery] int idProyecto, CancellationToken cancellationToken)
    {
        var resultado = await mediator.Send(new ObtenerFlujoReporteQuery(desde, hasta, idProyecto), cancellationToken);
        return Ok(ApiResponse<FlujoReporteResponse>.Exito(resultado));
    }

    // ---------- R14 Auditoria ----------
    [HttpGet("auditoria")]
    public async Task<ActionResult<ApiResponse<GTE.Application.Common.PagedResult<AuditoriaItemResponse>>>> ObtenerAuditoriaReporte(
        [FromQuery] DateOnly? desde, [FromQuery] DateOnly? hasta, [FromQuery] string? usuario, [FromQuery] string? entidad,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 50, [FromQuery] string? busqueda = null,
        CancellationToken cancellationToken = default)
    {
        var resultado = await mediator.Send(
            new ObtenerAuditoriaReporteQuery(desde, hasta, usuario, entidad, page, pageSize, busqueda), cancellationToken);
        return Ok(ApiResponse<GTE.Application.Common.PagedResult<AuditoriaItemResponse>>.Exito(resultado));
    }

    // ---------- R15 Detalle de actividades terminadas ----------
    [HttpGet("actividades-terminadas")]
    public async Task<ActionResult<ApiResponse<ActividadesTerminadasReporteResponse>>> ObtenerActividadesTerminadas(
        [FromQuery] DateOnly desde, [FromQuery] DateOnly hasta, [FromQuery] int? idEquipo,
        [FromQuery] int? idAsignado, [FromQuery] int? idProyecto, [FromQuery] int? idTipoWorkItem,
        [FromQuery] string? folio, CancellationToken cancellationToken)
    {
        var resultado = await mediator.Send(
            new ObtenerActividadesTerminadasQuery(desde, hasta, idEquipo, idAsignado, idProyecto, idTipoWorkItem, folio),
            cancellationToken);
        return Ok(ApiResponse<ActividadesTerminadasReporteResponse>.Exito(resultado));
    }

    [HttpGet("actividades-terminadas/exportar")]
    public async Task<IActionResult> ExportarActividadesTerminadas(
        [FromQuery] DateOnly desde, [FromQuery] DateOnly hasta, [FromQuery] int? idEquipo,
        [FromQuery] int? idAsignado, [FromQuery] int? idProyecto, [FromQuery] int? idTipoWorkItem,
        [FromQuery] string? folio, CancellationToken cancellationToken)
    {
        var r = await mediator.Send(
            new ObtenerActividadesTerminadasQuery(desde, hasta, idEquipo, idAsignado, idProyecto, idTipoWorkItem, folio),
            cancellationToken);

        var encabezados = new[]
        {
            "Folio", "Tipo", "Titulo", "Descripcion", "Proyecto", "Equipo", "Asignado", "Prioridad",
            "Sprint", "Release", "Horas en proceso", "Horas registradas", "Diferencia (horas)",
            "Fecha creacion", "Fecha inicio", "Fecha fin",
            "Fecha compromiso", "Espera (dias naturales)", "Espera (horas habiles)",
            "Resolucion (dias naturales)", "Resolucion (horas habiles)", "Entregado a tiempo",
        };

        var filas = r.Items.Select(i => (IReadOnlyList<object?>)
        [
            // Mismo caso que el R16: la descripcion es HTML del editor enriquecido y a la celda
            // tiene que llegar como texto.
            i.Folio, i.Tipo, i.Titulo, TextoPlano.DesdeHtml(i.Descripcion), i.Proyecto, i.Equipo,
            i.Asignado, i.Prioridad,
            i.Sprint, i.Release, AHoras(i.MinutosInvertidos), AHoras(i.MinutosRegistrados),
            AHoras(i.DiferenciaMinutos), i.FechaCreacion, i.FechaInicio, i.FechaFin,
            i.FechaCompromiso, i.DiasNaturalesEspera, AHoras(i.MinutosLaboralesEspera),
            i.DiasNaturalesResolucion, AHoras(i.MinutosLaboralesResolucion),
            i.EntregadoATiempo == null ? "-" : i.EntregadoATiempo.Value ? "Si" : "No",
        ]).ToList();

        // Las tres secciones van en una sola hoja, separadas por un renglon de titulo: el
        // exportador genera un libro de una hoja y el reporte se lee como un solo documento.
        if (r.Tickets.Count > 0)
        {
            filas.Add([]);
            filas.Add(["TICKETS RESUELTOS O CERRADOS"]);
            filas.Add(["Folio", "Categoria", "Titulo", "Solicitante", "Asignado", "Prioridad", "Estatus",
                "Horas en atencion", "Fecha creacion", "Primera respuesta", "Fecha resolucion",
                "Espera (dias naturales)", "Resolucion (dias naturales)", "Dentro de SLA"]);
            filas.AddRange(r.Tickets.Select(t => (IReadOnlyList<object?>)
            [
                t.Folio, t.Categoria, t.Titulo, t.Solicitante, t.Asignado, t.Prioridad, t.Estatus,
                AHoras(t.MinutosEnAtencion), t.FechaCreacion, t.FechaPrimeraRespuesta, t.FechaResolucion,
                t.DiasNaturalesEspera, t.DiasNaturalesResolucion,
                t.DentroDeSla == null ? "-" : t.DentroDeSla.Value ? "Si" : "No",
            ]));
        }

        if (r.Incidentes.Count > 0)
        {
            filas.Add([]);
            filas.Add(["INCIDENTES RESUELTOS O CERRADOS"]);
            filas.Add(["Folio", "Severidad", "Titulo", "Proyecto", "Estatus", "Causa raiz",
                "Horas en atencion", "Horas de indisponibilidad", "Fecha ocurrencia", "Fecha deteccion",
                "Fecha resolucion", "Deteccion (dias naturales)", "Resolucion (dias naturales)"]);
            filas.AddRange(r.Incidentes.Select(i => (IReadOnlyList<object?>)
            [
                i.Folio, i.Severidad, i.Titulo, i.Proyecto, i.Estatus, i.CausaRaiz,
                AHoras(i.MinutosEnAtencion), AHoras(i.MinutosIndisponibilidad),
                i.FechaOcurrencia, i.FechaDeteccion, i.FechaResolucion,
                i.DiasNaturalesDeteccion, i.DiasNaturalesResolucion,
            ]));
        }

        return ArchivoExcel("ActividadesTerminadas", encabezados, filas);
    }

    // ---------- R16 Gantt de actividades ----------
    [HttpGet("gantt-actividades")]
    public async Task<ActionResult<ApiResponse<GanttActividadesReporteResponse>>> ObtenerGanttActividades(
        [FromQuery] DateOnly desde, [FromQuery] DateOnly hasta, [FromQuery] int? idProyecto,
        [FromQuery] int? idAsignado, [FromQuery] int? idSprint,
        [FromQuery] AgrupacionGantt agruparPor = AgrupacionGantt.Ninguno,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 50, CancellationToken cancellationToken = default)
    {
        var resultado = await mediator.Send(
            new ObtenerGanttActividadesQuery(desde, hasta, idProyecto, idAsignado, idSprint, agruparPor, page, pageSize),
            cancellationToken);
        return Ok(ApiResponse<GanttActividadesReporteResponse>.Exito(resultado));
    }

    [HttpGet("gantt-actividades/exportar")]
    public async Task<IActionResult> ExportarGanttActividades(
        [FromQuery] DateOnly desde, [FromQuery] DateOnly hasta, [FromQuery] int? idProyecto,
        [FromQuery] int? idAsignado, [FromQuery] int? idSprint,
        [FromQuery] AgrupacionGantt agruparPor = AgrupacionGantt.Ninguno,
        CancellationToken cancellationToken = default)
    {
        // El Excel no se pagina: se pide todo y el query service recorta solo al tope de renglones.
        var r = await mediator.Send(
            new ObtenerGanttActividadesQuery(desde, hasta, idProyecto, idAsignado, idSprint, agruparPor, 1, int.MaxValue),
            cancellationToken);

        var encabezados = new[]
        {
            "Folio", "Tipo", "Actividad", "Descripcion", "Proyecto", "Sprint", "Responsable", "Estatus",
            "Fecha inicio", "Fecha fin", "Fecha compromiso", "Duracion (dias naturales)",
        };
        var filas = r.Pagina.Items.Select(a => (IReadOnlyList<object?>)
        [
            // La descripcion se guarda como HTML del editor enriquecido: a la celda va el texto
            // plano, si no el director lee las etiquetas en vez del contenido.
            a.Folio, a.Tipo, a.Titulo, TextoPlano.DesdeHtml(a.Descripcion), a.Proyecto,
            a.Sprint ?? "Sin sprint", a.Asignado ?? "-", a.Estatus,
            a.FechaInicio, a.FechaFin, a.FechaCompromiso,
            // Sin fecha de fin la actividad sigue abierta: se mide contra hoy y se marca como tal.
            Math.Round((decimal)((a.FechaFin ?? DateTime.Now) - a.FechaInicio).TotalDays, 2),
        ]).ToList();

        // El Excel del R16 no es una tabla de fechas: lleva el diagrama dibujado a la derecha,
        // que es lo que se revisa en direccion. Las barras van en el mismo orden que las filas.
        var barras = r.Pagina.Items
            .Select(a => new BarraGanttExcel(a.FechaInicio, a.FechaFin, a.IdEstatusWorkItem))
            .ToList();

        var contenido = exportador.GenerarLibroGantt(
            "GanttActividades", encabezados, filas,
            new GanttExcel(desde, hasta, barras,
                DescribirFiltrosGantt(r, desde, hasta, idProyecto, idAsignado, idSprint, agruparPor)));
        return File(contenido, TipoContenidoXlsx, "GanttActividades.xlsx");
    }

    // ---------- R19 Estado de proyectos ----------
    [HttpGet("estado-proyectos")]
    public async Task<ActionResult<ApiResponse<EstadoProyectosReporteResponse>>> ObtenerEstadoProyectos(
        [FromQuery] int? idPrograma, [FromQuery] int? idResponsable, [FromQuery] int? idEstatusProyecto,
        [FromQuery] bool incluirCerrados = false, CancellationToken cancellationToken = default)
    {
        var resultado = await mediator.Send(
            new ObtenerEstadoProyectosQuery(idPrograma, idResponsable, idEstatusProyecto, incluirCerrados),
            cancellationToken);
        return Ok(ApiResponse<EstadoProyectosReporteResponse>.Exito(resultado));
    }

    [HttpGet("estado-proyectos/exportar")]
    public async Task<IActionResult> ExportarEstadoProyectos(
        [FromQuery] int? idPrograma, [FromQuery] int? idResponsable, [FromQuery] int? idEstatusProyecto,
        [FromQuery] bool incluirCerrados = false, CancellationToken cancellationToken = default)
    {
        var r = await mediator.Send(
            new ObtenerEstadoProyectosQuery(idPrograma, idResponsable, idEstatusProyecto, incluirCerrados),
            cancellationToken);

        var encabezados = new[]
        {
            "Clave", "Proyecto", "Programa", "Responsable", "Estatus", "Semaforo", "Motivos", "Fecha inicio plan",
            "Fecha fin plan", "Dias de atraso", "% avance", "% calendario", "Work items", "Terminados", "Abiertos",
            "Abiertos sin asignar", "Abiertos sin compromiso", "Abiertos vencidos", "Horas presupuesto",
            "Horas registradas", "Bugs abiertos", "Riesgos abiertos", "Riesgos materializados", "Ultimo release",
            "Fecha ultimo release", "Releases en preparacion", "Terminados sin release", "Ultima actividad",
        };
        static string Color(int s) => s switch { 1 => "Verde", 2 => "Ambar", 3 => "Rojo", _ => "Sin calificar" };
        static IReadOnlyList<object?> Fila(EstadoProyectoResponse p) =>
        [
            p.Clave, p.Nombre, p.Programa, p.Responsable, p.Estatus, Color(p.Semaforo), string.Join("; ", p.Motivos),
            p.FechaInicioPlan, p.FechaFinPlan, p.DiasAtraso, p.PorcentajeAvance, p.PorcentajeCalendario,
            p.WorkItemsTotales, p.WorkItemsTerminados, p.WorkItemsAbiertos, p.AbiertosSinAsignar,
            p.AbiertosSinCompromiso, p.AbiertosVencidos, AHoras(p.MinutosPresupuesto), AHoras(p.MinutosRegistrados),
            p.BugsAbiertos, p.RiesgosAbiertos, p.RiesgosMaterializados, p.UltimoRelease, p.FechaUltimoRelease,
            p.ReleasesEnPreparacion, p.TerminadosSinRelease, p.UltimaActividad,
        ];

        var filas = r.Proyectos.Select(Fila).ToList();
        if (r.Mantenimiento.Count > 0)
        {
            filas.Add([]);
            filas.Add(["PROYECTOS DE MANTENIMIENTO"]);
            filas.AddRange(r.Mantenimiento.Select(Fila));
        }
        return ArchivoExcel("EstadoProyectos", encabezados, filas);
    }

    // ---------- R17 Trabajo pendiente ----------
    [HttpGet("trabajo-pendiente")]
    public async Task<ActionResult<ApiResponse<TrabajoPendienteReporteResponse>>> ObtenerTrabajoPendiente(
        [FromQuery] int? idEquipo, [FromQuery] int? idAsignado, [FromQuery] int? idProyecto,
        [FromQuery] int? idTipoWorkItem, [FromQuery] string? folio, [FromQuery] bool incluirSuspendidos = true,
        CancellationToken cancellationToken = default)
    {
        var resultado = await mediator.Send(
            new ObtenerTrabajoPendienteQuery(idEquipo, idAsignado, idProyecto, idTipoWorkItem, folio, incluirSuspendidos),
            cancellationToken);
        return Ok(ApiResponse<TrabajoPendienteReporteResponse>.Exito(resultado));
    }

    [HttpGet("trabajo-pendiente/exportar")]
    public async Task<IActionResult> ExportarTrabajoPendiente(
        [FromQuery] int? idEquipo, [FromQuery] int? idAsignado, [FromQuery] int? idProyecto,
        [FromQuery] int? idTipoWorkItem, [FromQuery] string? folio, [FromQuery] bool incluirSuspendidos = true,
        CancellationToken cancellationToken = default)
    {
        var r = await mediator.Send(
            new ObtenerTrabajoPendienteQuery(idEquipo, idAsignado, idProyecto, idTipoWorkItem, folio, incluirSuspendidos),
            cancellationToken);

        var encabezados = new[]
        {
            "Folio", "Tipo", "Titulo", "Descripcion", "Proyecto", "Equipo", "Asignado", "Prioridad",
            "Estatus", "Sprint", "Horas presupuesto", "Horas en proceso", "Fecha creacion", "Fecha inicio",
            "Fecha compromiso", "Dias abierto", "Vencida", "Revisiones pendientes",
        };

        var filas = r.Items.Select(i => (IReadOnlyList<object?>)
        [
            i.Folio, i.Tipo, i.Titulo, TextoPlano.DesdeHtml(i.Descripcion), i.Proyecto, i.Equipo,
            i.Asignado ?? "Sin asignar", i.Prioridad, i.Estatus, i.Sprint ?? "Sin sprint",
            AHoras(i.MinutosPresupuesto), AHoras(i.MinutosInvertidos), i.FechaCreacion, i.FechaInicio,
            i.FechaCompromiso, i.DiasAbierto, i.EsVencida ? "Si" : "No", i.RevisionesPendientes,
        ]).ToList();

        // Mismo formato que R15: las tres secciones en una sola hoja, separadas por un titulo.
        if (r.Tickets.Count > 0)
        {
            filas.Add([]);
            filas.Add(["TICKETS ABIERTOS"]);
            filas.Add(["Folio", "Categoria", "Titulo", "Solicitante", "Asignado", "Prioridad", "Estatus",
                "Horas en atencion", "Fecha creacion", "Primera respuesta", "Limite resolucion",
                "Dias abierto", "SLA vencido"]);
            filas.AddRange(r.Tickets.Select(t => (IReadOnlyList<object?>)
            [
                t.Folio, t.Categoria, t.Titulo, t.Solicitante, t.Asignado ?? "Sin asignar", t.Prioridad, t.Estatus,
                AHoras(t.MinutosEnAtencion), t.FechaCreacion, t.FechaPrimeraRespuesta, t.FechaLimiteResolucion,
                t.DiasAbierto, t.SlaVencido == null ? "-" : t.SlaVencido.Value ? "Si" : "No",
            ]));
        }

        if (r.Incidentes.Count > 0)
        {
            filas.Add([]);
            filas.Add(["INCIDENTES ABIERTOS"]);
            filas.Add(["Folio", "Severidad", "Titulo", "Proyecto", "Estatus", "Horas en atencion",
                "Horas de indisponibilidad", "Fecha ocurrencia", "Fecha deteccion", "Dias abierto"]);
            filas.AddRange(r.Incidentes.Select(i => (IReadOnlyList<object?>)
            [
                i.Folio, i.Severidad, i.Titulo, i.Proyecto, i.Estatus, AHoras(i.MinutosEnAtencion),
                AHoras(i.MinutosIndisponibilidad), i.FechaOcurrencia, i.FechaDeteccion, i.DiasAbierto,
            ]));
        }

        return ArchivoExcel("TrabajoPendiente", encabezados, filas);
    }

    /// <summary>
    /// Con que se corrio el reporte, para imprimirlo arriba del Excel. El archivo circula por
    /// correo fuera de la aplicacion: sin esto nadie puede saber si esta viendo un mes o un
    /// anio, ni un proyecto o todos.
    ///
    /// El nombre del proyecto y del responsable se toman del primer renglon devuelto: cuando el
    /// filtro esta puesto, TODOS los renglones comparten ese valor, asi que no hace falta ir a
    /// buscar el catalogo. Si el filtro no dejo nada que mostrar se cae al id, que sigue siendo
    /// mejor que no decir nada.
    /// </summary>
    private static List<string> DescribirFiltrosGantt(
        GanttActividadesReporteResponse reporte, DateOnly desde, DateOnly hasta,
        int? idProyecto, int? idAsignado, int? idSprint, AgrupacionGantt agruparPor)
    {
        var primero = reporte.Pagina.Items.FirstOrDefault();

        var proyecto = idProyecto is null
            ? "Todos"
            : primero?.Proyecto ?? $"#{idProyecto}";

        var responsable = idAsignado is null
            ? "Todos"
            : primero?.Asignado ?? $"#{idAsignado}";

        var sprint = idSprint is null
            ? "Todos"
            : primero?.Sprint ?? $"#{idSprint}";

        var agrupacion = agruparPor switch
        {
            AgrupacionGantt.Proyecto => "Proyecto",
            AgrupacionGantt.Usuario => "Responsable",
            _ => "Sin agrupar",
        };

        return
        [
            $"Periodo: {desde:dd/MM/yyyy} a {hasta:dd/MM/yyyy}",
            $"Proyecto: {proyecto}",
            $"Sprint: {sprint}",
            $"Responsable: {responsable}",
            $"Agrupado por: {agrupacion}",
            $"Actividades: {reporte.Pagina.TotalItems} ({reporte.TotalEnProgreso} en curso)",
            $"Generado: {DateTime.Now:dd/MM/yyyy HH:mm}",
        ];
    }

    /// <summary>Los minutos se exportan como horas decimales para que Excel pueda sumarlas.</summary>
    private static decimal? AHoras(int? minutos)
        => minutos == null ? null : Math.Round(minutos.Value / 60m, 2);

    private FileContentResult ArchivoExcel(string nombre, IReadOnlyList<string> encabezados, IReadOnlyList<IReadOnlyList<object?>> filas)
    {
        var contenido = exportador.GenerarLibro(nombre, encabezados, filas);
        return File(contenido, TipoContenidoXlsx, $"{nombre}.xlsx");
    }
}

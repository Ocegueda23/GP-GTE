using GTE.Application.DTOs.Responses.Costeo;
using GTE.Application.Interfaces;
using GTE.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GTE.Infrastructure.Services;

public class CosteoQueryService(FabricaContexto fabrica) : ICosteoQueryService
{
    public async Task<IReadOnlyList<TarifaNivelResponse>> ObtenerTarifasAsync(CancellationToken cancellationToken = default)
    {
        await using var contexto = fabrica.ConectarContexto<DbContextGTE>();
        return await Proyectar(contexto.TblTarifaNivel.AsNoTracking().Where(t => t.Activo), contexto)
            .OrderBy(t => t.Nivel).ThenByDescending(t => t.VigenciaDesde)
            .ToListAsync(cancellationToken);
    }

    public async Task<TarifaNivelResponse?> ObtenerTarifaAsync(int idTarifaNivel, CancellationToken cancellationToken = default)
    {
        await using var contexto = fabrica.ConectarContexto<DbContextGTE>();
        return await Proyectar(contexto.TblTarifaNivel.AsNoTracking().Where(t => t.IdTarifaNivel == idTarifaNivel), contexto)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<PresupuestoProyectoResponse>> ObtenerPresupuestosAsync(
        int idProyecto, CancellationToken cancellationToken = default)
    {
        await using var contexto = fabrica.ConectarContexto<DbContextGTE>();
        return await ProyectarPresupuestos(contexto.TblPresupuestoProyecto.AsNoTracking()
                .Where(p => p.IdProyecto == idProyecto && p.Activo), contexto)
            .OrderByDescending(p => p.Anio)
            .ToListAsync(cancellationToken);
    }

    public async Task<PresupuestoProyectoResponse?> ObtenerPresupuestoAsync(
        int idPresupuestoProyecto, CancellationToken cancellationToken = default)
    {
        await using var contexto = fabrica.ConectarContexto<DbContextGTE>();
        return await ProyectarPresupuestos(contexto.TblPresupuestoProyecto.AsNoTracking()
                .Where(p => p.IdPresupuestoProyecto == idPresupuestoProyecto), contexto)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<CostoProyectoResponse> ObtenerCostoProyectoAsync(
        int idProyecto, int anio, CancellationToken cancellationToken = default)
    {
        await using var contexto = fabrica.ConectarContexto<DbContextGTE>();

        var nombreProyecto = await contexto.TblProyecto.AsNoTracking()
            .Where(p => p.IdProyecto == idProyecto)
            .Select(p => p.Nombre)
            .FirstOrDefaultAsync(cancellationToken) ?? string.Empty;

        var presupuesto = await contexto.TblPresupuestoProyecto.AsNoTracking()
            .Where(p => p.IdProyecto == idProyecto && p.Anio == anio && p.Activo)
            .FirstOrDefaultAsync(cancellationToken);

        var desde = new DateOnly(anio, 1, 1);
        var hasta = new DateOnly(anio, 12, 31);

        var agrupado = await (
            from c in contexto.VwCostoRegistroTiempo.AsNoTracking()
            join u in contexto.TblUsuario.AsNoTracking() on c.IdUsuario equals u.IdUsuario
            where c.IdProyecto == idProyecto && c.Fecha >= desde && c.Fecha <= hasta
            group new { c.Minutos, c.Costo } by new { c.IdUsuario, u.Nombre } into g
            select new CostoUsuarioResponse
            {
                IdUsuario = g.Key.IdUsuario,
                Usuario = g.Key.Nombre,
                Minutos = g.Sum(x => (decimal)x.Minutos),
                Horas = g.Sum(x => (decimal)x.Minutos) / 60m,
                Costo = g.Sum(x => x.Costo)
            })
            .ToListAsync(cancellationToken);

        var detalle = agrupado.OrderByDescending(d => d.Costo).ToList();

        return new CostoProyectoResponse
        {
            IdProyecto = idProyecto,
            Proyecto = nombreProyecto,
            Anio = anio,
            MontoAutorizado = presupuesto?.MontoAutorizado ?? 0,
            HorasAutorizadas = presupuesto?.HorasAutorizadas ?? 0,
            HorasReales = detalle.Sum(d => d.Horas),
            CostoReal = detalle.Sum(d => d.Costo),
            DetallePorUsuario = detalle
        };
    }

    public async Task<CostoConsultaResponse> ObtenerCostoConsultaAsync(
        string agruparPor, DateOnly desde, DateOnly hasta, int? idProyecto, int? idSprint, int? idRelease,
        int? idUsuario, CancellationToken cancellationToken = default)
    {
        await using var contexto = fabrica.ConectarContexto<DbContextGTE>();

        // Base plana: una fila por registro de tiempo con las cuatro dimensiones ya resueltas.
        // Se agrupa despues por la columna elegida (TRAMPA EF 7.8: nada de filtrar sobre records).
        var baseConsulta =
            from rt in contexto.TblRegistroTiempo.AsNoTracking()
            join c in contexto.VwCostoRegistroTiempo.AsNoTracking() on rt.IdRegistroTiempo equals c.IdRegistroTiempo
            join w in contexto.TblWorkItem.AsNoTracking() on rt.IdWorkItem equals w.IdWorkItem
            where rt.Activo && rt.Fecha >= desde && rt.Fecha <= hasta
                && (idProyecto == null || w.IdProyecto == idProyecto)
                && (idSprint == null || w.IdSprint == idSprint)
                && (idRelease == null || w.IdRelease == idRelease)
                && (idUsuario == null || rt.IdUsuario == idUsuario)
            select new
            {
                w.IdWorkItem, w.IdProyecto, Proyecto = w.IdProyectoNavigation.Nombre,
                w.IdSprint, Sprint = w.IdSprintNavigation != null ? w.IdSprintNavigation.Nombre : null,
                FolioSprint = w.IdSprintNavigation != null ? w.IdSprintNavigation.Folio : null,
                w.IdRelease, Release = w.IdReleaseNavigation != null ? w.IdReleaseNavigation.Version : null,
                FolioRelease = w.IdReleaseNavigation != null ? w.IdReleaseNavigation.Folio : null,
                rt.IdUsuario, Usuario = rt.IdUsuarioNavigation.Nombre,
                c.Minutos, c.Costo, c.CostoHora,
            };

        var filas = agruparPor switch
        {
            "proyecto" => await baseConsulta
                .GroupBy(x => new { Id = (int?)x.IdProyecto, Nombre = x.Proyecto })
                .Select(g => new CostoConsultaFilaResponse
                {
                    Id = g.Key.Id, Nombre = g.Key.Nombre,
                    Horas = g.Sum(x => (decimal)x.Minutos) / 60m, Costo = g.Sum(x => x.Costo),
                    Items = g.Select(x => x.IdWorkItem).Distinct().Count(),
                    MinutosSinTarifa = g.Where(x => x.CostoHora == null).Sum(x => x.Minutos),
                }).ToListAsync(cancellationToken),
            "sprint" => await baseConsulta
                .GroupBy(x => new { Id = x.IdSprint, Nombre = x.Sprint, Folio = x.FolioSprint })
                .Select(g => new CostoConsultaFilaResponse
                {
                    Id = g.Key.Id, Folio = g.Key.Folio, Nombre = g.Key.Nombre ?? "Sin sprint",
                    Horas = g.Sum(x => (decimal)x.Minutos) / 60m, Costo = g.Sum(x => x.Costo),
                    Items = g.Select(x => x.IdWorkItem).Distinct().Count(),
                    MinutosSinTarifa = g.Where(x => x.CostoHora == null).Sum(x => x.Minutos),
                }).ToListAsync(cancellationToken),
            "release" => await baseConsulta
                .GroupBy(x => new { Id = x.IdRelease, Nombre = x.Release, Folio = x.FolioRelease })
                .Select(g => new CostoConsultaFilaResponse
                {
                    Id = g.Key.Id, Folio = g.Key.Folio, Nombre = g.Key.Nombre ?? "Sin release",
                    Horas = g.Sum(x => (decimal)x.Minutos) / 60m, Costo = g.Sum(x => x.Costo),
                    Items = g.Select(x => x.IdWorkItem).Distinct().Count(),
                    MinutosSinTarifa = g.Where(x => x.CostoHora == null).Sum(x => x.Minutos),
                }).ToListAsync(cancellationToken),
            _ => await baseConsulta
                .GroupBy(x => new { Id = (int?)x.IdUsuario, Nombre = x.Usuario })
                .Select(g => new CostoConsultaFilaResponse
                {
                    Id = g.Key.Id, Nombre = g.Key.Nombre,
                    Horas = g.Sum(x => (decimal)x.Minutos) / 60m, Costo = g.Sum(x => x.Costo),
                    Items = g.Select(x => x.IdWorkItem).Distinct().Count(),
                    MinutosSinTarifa = g.Where(x => x.CostoHora == null).Sum(x => x.Minutos),
                }).ToListAsync(cancellationToken),
        };

        var costoTotal = filas.Sum(f => f.Costo);
        foreach (var fila in filas)
        {
            fila.Horas = Math.Round(fila.Horas, 2);
            fila.Costo = Math.Round(fila.Costo, 2);
            fila.PorcentajeDelCosto = costoTotal == 0 ? 0 : Math.Round(fila.Costo * 100m / costoTotal, 1);
        }

        return new CostoConsultaResponse
        {
            Desde = desde, Hasta = hasta, AgruparPor = agruparPor,
            Horas = filas.Sum(f => f.Horas), Costo = Math.Round(costoTotal, 2),
            MinutosSinTarifa = filas.Sum(f => f.MinutosSinTarifa),
            Filas = filas.OrderByDescending(f => f.Costo).ThenBy(f => f.Nombre).ToList(),
        };
    }

    private static IQueryable<TarifaNivelResponse> Proyectar(
        IQueryable<Modelos.bdsGTE.TblTarifaNivel> tarifas, DbContextGTE contexto)
    {
        return from t in tarifas
               join n in contexto.TblNivel.AsNoTracking() on t.IdNivel equals n.IdNivel
               select new TarifaNivelResponse
               {
                   IdTarifaNivel = t.IdTarifaNivel,
                   IdNivel = t.IdNivel,
                   Nivel = n.Nombre,
                   CostoHora = t.CostoHora,
                   VigenciaDesde = t.VigenciaDesde
               };
    }

    private static IQueryable<PresupuestoProyectoResponse> ProyectarPresupuestos(
        IQueryable<Modelos.bdsGTE.TblPresupuestoProyecto> presupuestos, DbContextGTE contexto)
    {
        return from p in presupuestos
               join pr in contexto.TblProyecto.AsNoTracking() on p.IdProyecto equals pr.IdProyecto
               select new PresupuestoProyectoResponse
               {
                   IdPresupuestoProyecto = p.IdPresupuestoProyecto,
                   IdProyecto = p.IdProyecto,
                   Proyecto = pr.Nombre,
                   Anio = p.Anio,
                   MontoAutorizado = p.MontoAutorizado,
                   HorasAutorizadas = p.HorasAutorizadas
               };
    }
}

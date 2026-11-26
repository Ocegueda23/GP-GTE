using GTE.Application.Interfaces;
using GTE.Application.WorkItems.CargaMasiva;
using GTE.Domain.Administracion;
using GTE.Domain.WorkItems;
using GTE.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GTE.Infrastructure.Services;

/// <summary>Lectura de catalogos y datos vivos para la carga masiva de work items.</summary>
public class CargaMasivaQueryService(FabricaContexto fabrica) : ICargaMasivaQueryService
{
    public async Task<CatalogosCarga> ObtenerCatalogosAsync(CancellationToken cancellationToken = default)
    {
        await using var contexto = fabrica.ConectarContexto<DbContextGTE>();

        // Mismo criterio que el alta manual (CrearWorkItemHandler): proyecto activo y no cerrado
        // ni cancelado. Si no aparece aqui, tampoco se podria crear el elemento a mano.
        var proyectos = await contexto.TblProyecto.AsNoTracking()
            .Where(p => p.Activo
                        && p.IdEstatusProyecto != EstatusProyecto.Cerrado
                        && p.IdEstatusProyecto != EstatusProyecto.Cancelado)
            .OrderBy(p => p.Clave)
            .Select(p => new ProyectoCarga(p.IdProyecto, p.Clave, p.Nombre))
            .ToListAsync(cancellationToken);

        var tipos = await contexto.TblTipoWorkItem.AsNoTracking()
            .Where(t => t.Activo && t.Id != TiposWorkItem.Correccion)   // "Correccion" lo crea el flujo de incidentes
            .OrderBy(t => t.Id)
            .Select(t => new ElementoCatalogoCarga(t.Id, t.Nombre))
            .ToListAsync(cancellationToken);

        var prioridades = await contexto.TblPrioridad.AsNoTracking()
            .Where(p => p.Activo)
            .OrderBy(p => p.Id)
            .Select(p => new ElementoCatalogoCarga(p.Id, p.Nombre))
            .ToListAsync(cancellationToken);

        // Orden ascendente: la primera es la de menor Orden, la que usa el alta cuando no se elige.
        var complejidades = await contexto.TblComplejidad.AsNoTracking()
            .Where(c => c.Activo)
            .OrderBy(c => c.Orden)
            .Select(c => new ElementoCatalogoCarga(c.IdComplejidad, c.Nombre))
            .ToListAsync(cancellationToken);

        var usuarios = await contexto.TblUsuario.AsNoTracking()
            .Where(u => u.Activo)
            .OrderBy(u => u.Nombre)
            .Select(u => new UsuarioCarga(u.IdUsuario, u.Nombre, u.Correo, u.IdNivel))
            .ToListAsync(cancellationToken);

        return new CatalogosCarga(proyectos, tipos, prioridades, complejidades, usuarios);
    }

    public async Task<ContextoValidacionCarga> ObtenerContextoAsync(
        DateOnly desde, DateOnly hasta, CancellationToken cancellationToken = default)
    {
        var catalogos = await ObtenerCatalogosAsync(cancellationToken);

        await using var contexto = fabrica.ConectarContexto<DbContextGTE>();

        var matriz = await contexto.TblMatrizPresupuesto.AsNoTracking()
            .Where(m => m.Activo)
            .Select(m => new { m.IdComplejidad, m.IdNivel, m.Minutos, m.Puntos })
            .ToListAsync(cancellationToken);
        var matrizPorLlave = matriz.ToDictionary(
            m => (m.IdComplejidad, m.IdNivel), m => new PresupuestoMatriz(m.Minutos, m.Puntos));

        var enProceso = await contexto.TblWorkItem.AsNoTracking()
            .Where(w => w.Activo && w.IdEstatusWorkItem == EstatusWorkItem.EnProceso && w.IdAsignado != null)
            .Select(w => w.IdAsignado!.Value)
            .Distinct()
            .ToListAsync(cancellationToken);

        // Posibles duplicados: items activos que arrancaron en el rango de fechas del archivo.
        // El titulo se compara normalizado en memoria (sin acentos ni mayusculas), no en SQL.
        var inicioMin = desde.ToDateTime(TimeOnly.MinValue);
        var inicioMax = hasta.ToDateTime(TimeOnly.MaxValue);
        var candidatos = await contexto.TblWorkItem.AsNoTracking()
            .Where(w => w.Activo && w.IdAsignado != null && w.FechaInicio != null
                        && w.FechaInicio >= inicioMin && w.FechaInicio <= inicioMax)
            .Select(w => new { w.IdProyecto, w.Titulo, IdAsignado = w.IdAsignado!.Value, FechaInicio = w.FechaInicio!.Value })
            .ToListAsync(cancellationToken);
        var existentes = candidatos
            .Select(w => new ExistenteCarga(
                w.IdProyecto, ValidadorCargaMasiva.Normalizar(w.Titulo), w.IdAsignado, DateOnly.FromDateTime(w.FechaInicio)))
            .ToList();

        return new ContextoValidacionCarga(catalogos, matrizPorLlave, enProceso.ToHashSet(), existentes);
    }
}

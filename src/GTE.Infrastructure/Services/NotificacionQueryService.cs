using GTE.Application.DTOs.Responses.Notificaciones;
using GTE.Application.Interfaces;
using GTE.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GTE.Infrastructure.Services;

public class NotificacionQueryService(FabricaContexto fabrica) : INotificacionQueryService
{
    public async Task<NotificacionesPaginaResponse> ObtenerPorUsuarioAsync(
        int idUsuario, bool soloNoLeidas, int pagina, int tamano, CancellationToken cancellationToken = default)
    {
        await using var contexto = fabrica.ConectarContexto<DbContextGTE>();
        var consulta = contexto.TblNotificacion.AsNoTracking().Where(n => n.IdUsuario == idUsuario);
        if (soloNoLeidas)
        {
            consulta = consulta.Where(n => !n.Leida);
        }

        var total = await consulta.CountAsync(cancellationToken);

        var items = await consulta
            .OrderByDescending(n => n.FechaRegistro)
            .ThenByDescending(n => n.IdNotificacion)
            .Skip((pagina - 1) * tamano)
            .Take(tamano)
            .Select(n => new NotificacionResponse
            {
                IdNotificacion = n.IdNotificacion,
                Titulo = n.Titulo,
                Mensaje = n.Mensaje,
                Entidad = n.Entidad,
                IdEntidad = n.IdEntidad,
                Url = n.Url,
                Leida = n.Leida,
                FechaLeida = n.FechaLeida,
                FechaRegistro = n.FechaRegistro
            })
            .ToListAsync(cancellationToken);

        return new NotificacionesPaginaResponse { Total = total, Pagina = pagina, Tamano = tamano, Items = items };
    }

    public async Task<NotificacionResponse?> ObtenerPorIdAsync(
        long idNotificacion, CancellationToken cancellationToken = default)
    {
        await using var contexto = fabrica.ConectarContexto<DbContextGTE>();
        return await contexto.TblNotificacion.AsNoTracking()
            .Where(n => n.IdNotificacion == idNotificacion)
            .Select(n => new NotificacionResponse
            {
                IdNotificacion = n.IdNotificacion,
                Titulo = n.Titulo,
                Mensaje = n.Mensaje,
                Entidad = n.Entidad,
                IdEntidad = n.IdEntidad,
                Url = n.Url,
                Leida = n.Leida,
                FechaLeida = n.FechaLeida,
                FechaRegistro = n.FechaRegistro
            })
            .FirstOrDefaultAsync(cancellationToken);
    }
}

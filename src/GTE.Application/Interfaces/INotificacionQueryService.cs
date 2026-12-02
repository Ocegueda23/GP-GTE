using GTE.Application.DTOs.Responses.Notificaciones;

namespace GTE.Application.Interfaces;

public interface INotificacionQueryService
{
    Task<NotificacionesPaginaResponse> ObtenerPorUsuarioAsync(
        int idUsuario, bool soloNoLeidas, int pagina, int tamano, CancellationToken cancellationToken = default);

    Task<NotificacionResponse?> ObtenerPorIdAsync(long idNotificacion, CancellationToken cancellationToken = default);
}

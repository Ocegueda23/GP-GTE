using GTE.Application.DTOs.Responses.Notificaciones;
using GTE.Application.Interfaces;
using GTE.Domain.Exceptions;
using MediatR;

namespace GTE.Application.Notificaciones.Queries;

public record ObtenerNotificacionesQuery(bool SoloNoLeidas, int Pagina = 1, int Tamano = 5)
    : IRequest<NotificacionesPaginaResponse>;

public class ObtenerNotificacionesHandler(
    INotificacionQueryService consultas,
    IProveedorUsuarioActual proveedorUsuario)
    : IRequestHandler<ObtenerNotificacionesQuery, NotificacionesPaginaResponse>
{
    /// <summary>Tope por pagina: ninguna llamada puede traer la bandeja completa de golpe.</summary>
    private const int TamanoMaximo = 100;

    public async Task<NotificacionesPaginaResponse> Handle(
        ObtenerNotificacionesQuery query, CancellationToken cancellationToken)
    {
        var usuario = await proveedorUsuario.ObtenerAsync(cancellationToken)
            ?? throw new ForbiddenException("La identidad actual no esta registrada como usuario de GTE.");

        var pagina = Math.Max(1, query.Pagina);
        var tamano = Math.Clamp(query.Tamano, 1, TamanoMaximo);
        return await consultas.ObtenerPorUsuarioAsync(
            usuario.IdUsuario, query.SoloNoLeidas, pagina, tamano, cancellationToken);
    }
}

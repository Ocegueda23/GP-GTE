namespace GTE.Application.DTOs.Responses.Notificaciones;

/// <summary>Pagina de notificaciones del usuario con el total que cumple el filtro.</summary>
public class NotificacionesPaginaResponse
{
    public int Total { get; set; }
    public int Pagina { get; set; }
    public int Tamano { get; set; }
    public IReadOnlyList<NotificacionResponse> Items { get; set; } = [];
}

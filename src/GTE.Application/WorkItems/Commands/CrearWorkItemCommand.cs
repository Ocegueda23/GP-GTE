using FluentValidation;
using GTE.Application.DTOs.Request.WorkItems;
using GTE.Application.DTOs.Responses.WorkItems;
using GTE.Application.Interfaces;
using GTE.Domain.Administracion;
using GTE.Domain.Exceptions;
using GTE.Domain.Archivos;
using GTE.Domain.Interfaces;
using GTE.Domain.Planeacion;
using GTE.Domain.WorkItems;
using MediatR;

namespace GTE.Application.WorkItems.Commands;

public record CrearWorkItemCommand(WorkItemCrearRequest Datos) : IRequest<WorkItemResponse>;

public class CrearWorkItemValidator : AbstractValidator<CrearWorkItemCommand>
{
    public CrearWorkItemValidator()
    {
        RuleFor(c => c.Datos.Titulo).NotEmpty().WithMessage("El titulo es obligatorio.")
            .MaximumLength(200);
        RuleFor(c => c.Datos.IdProyecto).GreaterThan(0).WithMessage("El proyecto es obligatorio.");
        RuleFor(c => c.Datos.IdTipoWorkItem).GreaterThan(0).WithMessage("El tipo es obligatorio.");
        RuleFor(c => c.Datos.IdPrioridad).GreaterThan(0).WithMessage("La prioridad es obligatoria.");
        // Sin NotNull aqui a proposito: este comando tambien lo reutilizan flujos internos
        // sin momento de captura humana (ConvertirSolicitudCommand, VincularCorrectivoIncidenteCommand,
        // EscalarTicketCommand, CalidadCommands al crear un bug desde una ejecucion fallida) --
        // ver CrearWorkItemHandler.Handle, que rellena un default cuando viene null. La UI de
        // alta manual (NuevoItemModal.tsx) SI la exige como campo obligatorio, para que una
        // persona la elija a conciencia en el camino principal.
    }
}

public class CrearWorkItemHandler(
    IWorkItemRepository repositorio,
    IWorkItemQueryService consultas,
    IGeneradorFolios folios,
    IVerificadorPermisos permisos,
    ISanitizadorHtml sanitizador,
    IProveedorUsuarioActual proveedorUsuario,
    IPlaneacionRepository planeacion,
    IArchivoRepository archivos) : IRequestHandler<CrearWorkItemCommand, WorkItemResponse>
{
    public async Task<WorkItemResponse> Handle(CrearWorkItemCommand command, CancellationToken cancellationToken)
    {
        var datos = command.Datos;
        var descripcion = string.IsNullOrWhiteSpace(datos.Descripcion) ? null : sanitizador.Sanitizar(datos.Descripcion);

        var proyecto = await repositorio.ObtenerProyectoAsync(datos.IdProyecto, cancellationToken)
            ?? throw new NotFoundException("Proyecto", datos.IdProyecto);
        if (!proyecto.Activo)
        {
            throw new BusinessException("El proyecto esta inactivo; no admite elementos nuevos.");
        }
        if (proyecto.IdEstatusProyecto is EstatusProyecto.Cerrado or EstatusProyecto.Cancelado)
        {
            throw new BusinessException("El proyecto esta cerrado; no admite elementos nuevos.");
        }

        // Proyecto administrado: crear elementos exige un permiso especifico ademas del
        // flujo normal; en proyectos no administrados no cambia nada (decision del equipo).
        if (proyecto.Administrado)
        {
            await permisos.ExigirPermisoAsync(PermisosWorkItem.CrearEnAdministrado, datos.IdProyecto, cancellationToken);
        }

        // RN-GTE-012: agregar una subtarea a un elemento ajeno (asignado a otra persona
        // o sin asignar) cuenta como "modificar" el padre -- mismo gate que
        // RegistrarTiempoCommand/CambiarEstatusWorkItemCommand. Sin asignar cuenta como
        // ajeno (decision del equipo 2026-08-02).
        if (datos.IdPadre.HasValue)
        {
            var usuarioActual = await proveedorUsuario.ObtenerAsync(cancellationToken)
                ?? throw new ForbiddenException("La identidad actual no esta registrada como usuario de GTE.");
            var estadoPadre = await repositorio.ObtenerEstadoAsync(datos.IdPadre.Value, cancellationToken)
                ?? throw new NotFoundException("WorkItem", datos.IdPadre.Value);

            var esAjeno = estadoPadre.IdAsignado != usuarioActual.IdUsuario;
            if (esAjeno)
            {
                await permisos.ExigirPermisoAsync(PermisosWorkItem.ModificarAjeno, estadoPadre.IdProyecto, cancellationToken);
            }
        }

        // Bandera del proyecto: la fecha compromiso es obligatoria desde el alta del item
        // (tblProyecto.FechaCompromisoObligatoria). En el resto de proyectos sigue opcional.
        if (proyecto.FechaCompromisoObligatoria && !datos.FechaCompromiso.HasValue)
        {
            throw new BusinessException("Este proyecto exige fecha compromiso desde que se crea el elemento.");
        }

        // RN-GTE-011: compromiso en el pasado solo con permiso
        if (datos.FechaCompromiso.HasValue && datos.FechaCompromiso.Value.Date < DateTime.Today
            && !await permisos.TienePermisoAsync(PermisosWorkItem.ModificarCompromiso, datos.IdProyecto, cancellationToken))
        {
            throw new BusinessException("La fecha compromiso no puede ser anterior a hoy.");
        }

        // La complejidad nunca queda vacia: si quien crea el item no la trae (flujos
        // internos que no tienen un momento de captura humana), se usa la de menor Orden
        // activa como default -- asi RN-GTE-015 siempre tiene con que calcular presupuesto,
        // sin bloquear esos flujos ni obligarlos a construir su propio selector.
        var idComplejidadEfectiva = datos.IdComplejidad
            ?? await repositorio.ObtenerComplejidadPorDefectoAsync(cancellationToken);

        // RN-GTE-015: presupuesto (minutos + puntos de historia) congelado al asignar
        // (matriz complejidad x nivel del asignado)
        var (minutosPresupuesto, puntosHistoria) = await CalcularPresupuestoAsync(
            repositorio, idComplejidadEfectiva, datos.IdAsignado, cancellationToken);

        // El sprint es opcional en el alta (null = queda en el backlog); comprometerlo desde
        // aqui pasa por las mismas reglas que moverlo en el detalle del sprint (RN-GTE-019).
        if (datos.IdSprint.HasValue)
        {
            await ExigirSprintAbiertoAsync(planeacion, permisos, datos.IdSprint.Value, cancellationToken);
        }

        var folio = await folios.GenerarAsync(proyecto.Clave, cancellationToken: cancellationToken);

        // El estatus inicial lo fija el backend (Pendiente); el repositorio siembra el historial
        var idWorkItem = await repositorio.CrearAsync(new WorkItemNuevo(
            folio, datos.IdTipoWorkItem, datos.IdPadre, datos.IdProyecto, datos.IdSolicitud,
            datos.Titulo.Trim(), descripcion, datos.CriteriosAceptacion, datos.IdPrioridad,
            idComplejidadEfectiva, datos.IdAsignado, datos.IdSolicitante, puntosHistoria,
            minutosPresupuesto, datos.FechaCompromiso, datos.IdUsuarioSolicitante,
            datos.IdSprint), cancellationToken);

        // Las imagenes pegadas durante el alta se subieron en borrador (sin vinculo, porque la
        // entidad aun no tenia Id): ahora que existe, se adjuntan.
        await archivos.VincularBorradoresAsync(
            "WorkItem", idWorkItem, ReferenciasImagenes.ObtenerGuids(descripcion), cancellationToken);

        return await consultas.ObtenerPorIdAsync(idWorkItem, cancellationToken)
            ?? throw new NotFoundException("WorkItem", idWorkItem);
    }

    /// <summary>
    /// RN-GTE-019: comprometer un elemento a un sprint exige el mismo permiso y valida lo
    /// mismo que AsignarSprintHandler (unico dueno de la regla): sprint existente y no
    /// cerrado. Compartida por el alta y la edicion del WorkItem para no tener dos versiones
    /// de la regla segun por donde entre el cambio.
    /// </summary>
    internal static async Task ExigirSprintAbiertoAsync(
        IPlaneacionRepository planeacion, IVerificadorPermisos permisos, int idSprint,
        CancellationToken cancellationToken)
    {
        await permisos.ExigirPermisoAsync(PermisosPlaneacion.GestionarSprints, null, cancellationToken);

        var sprint = await planeacion.ObtenerEstadoSprintAsync(idSprint, cancellationToken)
            ?? throw new NotFoundException("Sprint", idSprint);
        if (sprint.IdEstatus == EstatusSprint.Cerrado)
        {
            throw new BusinessException("No se pueden agregar elementos a un sprint cerrado.");
        }
    }

    /// <summary>
    /// RN-GTE-015: minutos de presupuesto y puntos de historia se derivan siempre de
    /// tblMatrizPresupuesto (complejidad x nivel del asignado) -- nunca se capturan a mano.
    /// Sin asignado (o sin nivel capturado en el asignado) no hay como resolver la matriz,
    /// ambos quedan en null hasta que se asigne.
    /// </summary>
    internal static async Task<(int? Minutos, decimal? Puntos)> CalcularPresupuestoAsync(
        IWorkItemRepository repositorio, int? idComplejidad, int? idAsignado, CancellationToken cancellationToken)
    {
        if (!idComplejidad.HasValue || !idAsignado.HasValue)
        {
            return (null, null);
        }

        var usuario = await repositorio.ObtenerUsuarioAsync(idAsignado.Value, cancellationToken);
        if (usuario is null || !usuario.Activo)
        {
            throw new BusinessException("El asignado no existe o esta inactivo.");
        }

        if (!usuario.IdNivel.HasValue)
        {
            return (null, null);
        }

        var presupuesto = await repositorio.ObtenerPresupuestoMatrizAsync(idComplejidad.Value, usuario.IdNivel.Value, cancellationToken);
        return (presupuesto?.Minutos, presupuesto?.Puntos);
    }
}

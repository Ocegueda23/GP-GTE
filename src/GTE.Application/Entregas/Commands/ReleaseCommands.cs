using FluentValidation;
using GTE.Application.Common;
using GTE.Application.DTOs.Request.Entregas;
using GTE.Application.DTOs.Responses.Entregas;
using GTE.Application.Interfaces;
using GTE.Domain.Archivos;
using GTE.Domain.Entregas;
using GTE.Domain.Exceptions;
using GTE.Domain.Interfaces;
using GTE.Domain.WorkItems;
using MediatR;

namespace GTE.Application.Entregas.Commands;

/* ---------- Alta ---------- */

public record CrearReleaseCommand(ReleaseCrearRequest Datos) : IRequest<ReleaseDetalleResponse>;

public class CrearReleaseValidator : AbstractValidator<CrearReleaseCommand>
{
    public CrearReleaseValidator()
    {
        RuleFor(c => c.Datos.IdProyecto).GreaterThan(0).WithMessage("El proyecto es obligatorio.");
        RuleFor(c => c.Datos.Version).NotEmpty().WithMessage("La version es obligatoria.")
            .MaximumLength(50)
            .Matches(@"^\d+\.\d+(\.\d+)?([-.].+)?$")
            .WithMessage("Usa versionado semantico, por ejemplo 2.11.0.");
    }
}

public class CrearReleaseHandler(
    IEntregaRepository repositorio,
    IEntregaQueryService consultas,
    IGeneradorFolios folios,
    IWorkItemRepository workItems,
    IVerificadorPermisos permisos) : IRequestHandler<CrearReleaseCommand, ReleaseDetalleResponse>
{
    public async Task<ReleaseDetalleResponse> Handle(CrearReleaseCommand command, CancellationToken cancellationToken)
    {
        await permisos.ExigirPermisoAsync(PermisosEntregas.Crear, command.Datos.IdProyecto, cancellationToken);

        var proyecto = await workItems.ObtenerProyectoAsync(command.Datos.IdProyecto, cancellationToken)
            ?? throw new NotFoundException("Proyecto", command.Datos.IdProyecto);

        if (await repositorio.ExisteVersionAsync(command.Datos.IdProyecto, command.Datos.Version, cancellationToken))
        {
            throw new ConflictException(
                $"El proyecto ya tiene un release con la version {command.Datos.Version}.");
        }

        var folio = await folios.GenerarAsync(
            $"REL-{proyecto.Clave}", 3, cancellationToken);

        var id = await repositorio.CrearReleaseAsync(new ReleaseNuevo(
            command.Datos.IdProyecto, command.Datos.Version.Trim(), folio,
            command.Datos.NotasVersion, command.Datos.FechaPlan), cancellationToken);

        return await consultas.ObtenerDetalleAsync(id, cancellationToken)
            ?? throw new NotFoundException("Release", id);
    }
}

/* ---------- Envio de sprint a release (paso aparte tras cerrar el sprint) ---------- */

public record EnviarSprintAReleaseCommand(int IdSprint, EnviarSprintAReleaseRequest Datos)
    : IRequest<ReleaseDetalleResponse>;

public class EnviarSprintAReleaseValidator : AbstractValidator<EnviarSprintAReleaseCommand>
{
    public EnviarSprintAReleaseValidator()
    {
        RuleFor(c => c.IdSprint).GreaterThan(0);
        RuleFor(c => c.Datos.IdProyecto).GreaterThan(0).WithMessage("El proyecto es obligatorio.");
        RuleFor(c => c.Datos.VersionNueva)
            .NotEmpty().WithMessage("La version es obligatoria para crear un release nuevo.")
            .MaximumLength(50)
            .Matches(@"^\d+\.\d+(\.\d+)?([-.].+)?$").WithMessage("Usa versionado semantico, por ejemplo 2.11.0.")
            .When(c => c.Datos.IdReleaseExistente is null || c.Datos.IdReleaseExistente <= 0);
    }
}

/// <summary>
/// RN-GTE-018 complementaria: en vez de que a alguien se le olvide meter a un release lo
/// que un sprint termino, este comando manda todo lo disponible de un proyecto de un
/// jalon -- a un release ya En Preparacion de ese proyecto, o a uno nuevo si no hay.
/// Recalcula los disponibles contra la BD (no confia en lo que mande el front).
/// </summary>
public class EnviarSprintAReleaseHandler(
    IEntregaRepository repositorio,
    IEntregaQueryService consultas,
    IGeneradorFolios folios,
    IWorkItemRepository workItems,
    IVerificadorPermisos permisos) : IRequestHandler<EnviarSprintAReleaseCommand, ReleaseDetalleResponse>
{
    public async Task<ReleaseDetalleResponse> Handle(
        EnviarSprintAReleaseCommand command, CancellationToken cancellationToken)
    {
        var datos = command.Datos;
        await permisos.ExigirPermisoAsync(PermisosEntregas.Crear, datos.IdProyecto, cancellationToken);

        var cobertura = await consultas.ObtenerCoberturaReleaseSprintAsync(command.IdSprint, cancellationToken);
        var proyecto = cobertura.Proyectos.FirstOrDefault(p => p.IdProyecto == datos.IdProyecto);
        if (proyecto is null || proyecto.Disponibles.Count == 0)
        {
            throw new BusinessException(
                "No hay elementos de este sprint listos para enviar a un release en ese proyecto.");
        }

        int idRelease;
        if (datos.IdReleaseExistente.HasValue)
        {
            var release = await repositorio.ObtenerEstadoAsync(datos.IdReleaseExistente.Value, cancellationToken)
                ?? throw new NotFoundException("Release", datos.IdReleaseExistente.Value);
            if (release.IdProyecto != datos.IdProyecto)
            {
                throw new BusinessException("El release indicado no pertenece a ese proyecto.");
            }
            if (release.IdEstatus != EstatusRelease.EnPreparacion)
            {
                throw new BusinessException("El contenido solo se modifica mientras el release esta En Preparacion.");
            }
            idRelease = release.IdRelease;
        }
        else
        {
            var version = datos.VersionNueva!.Trim();
            if (await repositorio.ExisteVersionAsync(datos.IdProyecto, version, cancellationToken))
            {
                throw new ConflictException($"El proyecto ya tiene un release con la version {version}.");
            }

            var infoProyecto = await workItems.ObtenerProyectoAsync(datos.IdProyecto, cancellationToken)
                ?? throw new NotFoundException("Proyecto", datos.IdProyecto);
            var folio = await folios.GenerarAsync(
                $"REL-{infoProyecto.Clave}", 3, cancellationToken);

            idRelease = await repositorio.CrearReleaseAsync(
                new ReleaseNuevo(datos.IdProyecto, version, folio, null, null), cancellationToken);
        }

        foreach (var item in proyecto.Disponibles)
        {
            await repositorio.AgregarWorkItemAsync(idRelease, item.IdWorkItem, cancellationToken);
        }

        return await consultas.ObtenerDetalleAsync(idRelease, cancellationToken)
            ?? throw new NotFoundException("Release", idRelease);
    }
}

/* ---------- Contenido ---------- */

public record AgregarContenidoCommand(int IdRelease, AgregarContenidoRequest Datos) : IRequest<ReleaseDetalleResponse>;

public class AgregarContenidoValidator : AbstractValidator<AgregarContenidoCommand>
{
    public AgregarContenidoValidator()
    {
        RuleFor(c => c.IdRelease).GreaterThan(0);
        RuleFor(c => c.Datos.IdsWorkItem).NotEmpty().WithMessage("Indica que elementos entran al release.");
    }
}

/// <summary>
/// RN-GTE-031: al release solo entran elementos Terminados y sin hallazgos de revision
/// pendientes. El contenido se congela cuando el release pasa a aprobacion.
/// </summary>
public class AgregarContenidoHandler(
    IEntregaRepository repositorio,
    IEntregaQueryService consultas,
    IVerificadorPermisos permisos) : IRequestHandler<AgregarContenidoCommand, ReleaseDetalleResponse>
{
    public async Task<ReleaseDetalleResponse> Handle(
        AgregarContenidoCommand command, CancellationToken cancellationToken)
    {
        var release = await repositorio.ObtenerEstadoAsync(command.IdRelease, cancellationToken)
            ?? throw new NotFoundException("Release", command.IdRelease);

        await permisos.ExigirPermisoAsync(PermisosEntregas.Crear, release.IdProyecto, cancellationToken);

        if (release.IdEstatus != EstatusRelease.EnPreparacion)
        {
            throw new BusinessException(
                "El contenido solo se modifica mientras el release esta En Preparacion.");
        }

        var rechazados = new List<object>();
        foreach (var idWorkItem in command.Datos.IdsWorkItem.Distinct())
        {
            var candidato = await repositorio.ObtenerCandidatoAsync(idWorkItem, cancellationToken);
            if (candidato is null)
            {
                rechazados.Add(new { idWorkItem, motivo = "No existe." });
                continue;
            }
            if (candidato.IdEstatus != EstatusWorkItem.Terminado)
            {
                rechazados.Add(new { candidato.Folio, motivo = "No esta terminado." });
                continue;
            }
            if (candidato.RevisionesPendientes > 0)
            {
                rechazados.Add(new { candidato.Folio, motivo = "Tiene hallazgos de revision sin corregir." });
                continue;
            }

            await repositorio.AgregarWorkItemAsync(command.IdRelease, idWorkItem, cancellationToken);
        }

        if (rechazados.Count > 0)
        {
            throw new ConflictException(
                "Algunos elementos no pueden entrar al release todavia.", new { rechazados });
        }

        return await consultas.ObtenerDetalleAsync(command.IdRelease, cancellationToken)
            ?? throw new NotFoundException("Release", command.IdRelease);
    }
}

public record QuitarContenidoCommand(int IdRelease, int IdWorkItem) : IRequest<Unit>;

public class QuitarContenidoHandler(
    IEntregaRepository repositorio,
    IVerificadorPermisos permisos) : IRequestHandler<QuitarContenidoCommand, Unit>
{
    public async Task<Unit> Handle(QuitarContenidoCommand command, CancellationToken cancellationToken)
    {
        var release = await repositorio.ObtenerEstadoAsync(command.IdRelease, cancellationToken)
            ?? throw new NotFoundException("Release", command.IdRelease);

        await permisos.ExigirPermisoAsync(PermisosEntregas.Crear, release.IdProyecto, cancellationToken);

        if (release.IdEstatus != EstatusRelease.EnPreparacion)
        {
            throw new BusinessException("El contenido ya esta congelado para este release.");
        }

        await repositorio.QuitarWorkItemAsync(command.IdRelease, command.IdWorkItem, cancellationToken);
        return Unit.Value;
    }
}

/* ---------- Artefactos ---------- */

public record AgregarArtefactoCommand(int IdRelease, ArtefactoAgregarRequest Datos) : IRequest<int>;

public class AgregarArtefactoValidator : AbstractValidator<AgregarArtefactoCommand>
{
    public AgregarArtefactoValidator()
    {
        RuleFor(c => c.IdRelease).GreaterThan(0);
        RuleFor(c => c.Datos.Nombre).NotEmpty().WithMessage("El nombre del artefacto es obligatorio.")
            .MaximumLength(200);
        RuleFor(c => c.Datos.IdTipoArtefacto).GreaterThan(0);
        RuleFor(c => c.Datos.JustificacionIrreversible).MaximumLength(500);
    }
}

/// <summary>
/// RN-GTE-032: todo script SQL del release necesita su script de rollback pareado
/// o una justificacion explicita de por que el cambio es irreversible.
/// </summary>
public class AgregarArtefactoHandler(
    IEntregaRepository repositorio,
    IArchivoRepository archivos,
    ISanitizadorHtml sanitizador,
    IVerificadorPermisos permisos) : IRequestHandler<AgregarArtefactoCommand, int>
{
    public async Task<int> Handle(AgregarArtefactoCommand command, CancellationToken cancellationToken)
    {
        var release = await repositorio.ObtenerEstadoAsync(command.IdRelease, cancellationToken)
            ?? throw new NotFoundException("Release", command.IdRelease);

        await permisos.ExigirPermisoAsync(PermisosEntregas.Crear, release.IdProyecto, cancellationToken);

        if (release.IdEstatus != EstatusRelease.EnPreparacion)
        {
            throw new BusinessException("Los artefactos solo se agregan mientras el release esta En Preparacion.");
        }

        var instrucciones = InstruccionesHtml.Limpiar(
            sanitizador, command.Datos.InstruccionesImplementacion);

        var idArtefacto = await repositorio.AgregarArtefactoAsync(new ArtefactoNuevo(
            command.IdRelease, command.Datos.Nombre.Trim(), command.Datos.IdTipoArtefacto,
            command.Datos.HashSha256, command.Datos.OrdenEjecucion,
            command.Datos.IdArtefactoRollback, command.Datos.JustificacionIrreversible,
            instrucciones, LimpiarVersion(command.Datos.VersionArtefacto)), cancellationToken);

        // Las imagenes pegadas en el instructivo se subieron en borrador; se adjuntan al
        // release (no al artefacto: el adjunto vive a nivel de la entrega, y sin vinculo
        // el job de purga las borraria por huerfanas).
        await archivos.VincularBorradoresAsync(
            "Release", command.IdRelease, ReferenciasImagenes.ObtenerGuids(instrucciones), cancellationToken);

        return idArtefacto;
    }

    /// <summary>
    /// La version del artefacto es texto libre (conviven 4 digitos de aplicacion y 3 de
    /// procedimiento almacenado), asi que solo se recorta: vacio se guarda como NULL para
    /// que el reporte impreso no muestre una celda con espacios.
    /// </summary>
    internal static string? LimpiarVersion(string? version)
    {
        return string.IsNullOrWhiteSpace(version) ? null : version.Trim();
    }
}

/* ---------- Edicion de artefactos ---------- */

public record EditarArtefactoCommand(
    int IdRelease, int IdArtefacto, ArtefactoEditarRequest Datos) : IRequest<Unit>;

public class EditarArtefactoValidator : AbstractValidator<EditarArtefactoCommand>
{
    public EditarArtefactoValidator()
    {
        RuleFor(c => c.IdRelease).GreaterThan(0);
        RuleFor(c => c.IdArtefacto).GreaterThan(0);
        RuleFor(c => c.Datos.Nombre).NotEmpty().WithMessage("El nombre del artefacto es obligatorio.")
            .MaximumLength(200);
        RuleFor(c => c.Datos.IdTipoArtefacto).GreaterThan(0);
        RuleFor(c => c.Datos.JustificacionIrreversible).MaximumLength(500);
        RuleFor(c => c.Datos.VersionArtefacto).MaximumLength(50);
    }
}

public class EditarArtefactoHandler(
    IEntregaRepository repositorio,
    IArchivoRepository archivos,
    ISanitizadorHtml sanitizador,
    IVerificadorPermisos permisos) : IRequestHandler<EditarArtefactoCommand, Unit>
{
    public async Task<Unit> Handle(EditarArtefactoCommand command, CancellationToken cancellationToken)
    {
        var release = await repositorio.ObtenerEstadoAsync(command.IdRelease, cancellationToken)
            ?? throw new NotFoundException("Release", command.IdRelease);

        await permisos.ExigirPermisoAsync(PermisosEntregas.Crear, release.IdProyecto, cancellationToken);

        if (release.IdEstatus != EstatusRelease.EnPreparacion)
        {
            throw new BusinessException("Los artefactos solo se editan mientras el release esta En Preparacion.");
        }

        // Un artefacto no puede ser su propia reversa: quedaria cumpliendo RN-GTE-032
        // contra si mismo y el release pasaria el gate sin rollback real.
        if (command.Datos.IdArtefactoRollback == command.IdArtefacto)
        {
            throw new BusinessException("Un artefacto no puede ser su propia reversa.");
        }

        var instrucciones = InstruccionesHtml.Limpiar(
            sanitizador, command.Datos.InstruccionesImplementacion);

        var actualizado = await repositorio.EditarArtefactoAsync(new ArtefactoEditar(
            command.IdRelease, command.IdArtefacto, command.Datos.Nombre.Trim(),
            command.Datos.IdTipoArtefacto, command.Datos.HashSha256, command.Datos.OrdenEjecucion,
            command.Datos.IdArtefactoRollback, command.Datos.JustificacionIrreversible,
            instrucciones, AgregarArtefactoHandler.LimpiarVersion(command.Datos.VersionArtefacto)),
            cancellationToken);

        if (!actualizado)
        {
            throw new NotFoundException("Artefacto", command.IdArtefacto);
        }

        await archivos.VincularBorradoresAsync(
            "Release", command.IdRelease, ReferenciasImagenes.ObtenerGuids(instrucciones), cancellationToken);

        return Unit.Value;
    }
}

/* ---------- Edicion de respaldos ---------- */

public record EditarRespaldoCommand(
    int IdRelease, int IdRespaldo, RespaldoEditarRequest Datos) : IRequest<Unit>;

public class EditarRespaldoValidator : AbstractValidator<EditarRespaldoCommand>
{
    public EditarRespaldoValidator()
    {
        RuleFor(c => c.IdRelease).GreaterThan(0);
        RuleFor(c => c.IdRespaldo).GreaterThan(0);
        RuleFor(c => c.Datos.IdTipoRespaldo).GreaterThan(0);
        RuleFor(c => c.Datos.Descripcion).NotEmpty()
            .WithMessage("El nombre o ubicacion del respaldo es obligatorio.")
            .MaximumLength(500);
    }
}

public class EditarRespaldoHandler(
    IEntregaRepository repositorio,
    IVerificadorPermisos permisos) : IRequestHandler<EditarRespaldoCommand, Unit>
{
    public async Task<Unit> Handle(EditarRespaldoCommand command, CancellationToken cancellationToken)
    {
        var release = await repositorio.ObtenerEstadoAsync(command.IdRelease, cancellationToken)
            ?? throw new NotFoundException("Release", command.IdRelease);

        await permisos.ExigirPermisoAsync(PermisosEntregas.Crear, release.IdProyecto, cancellationToken);

        if (release.IdEstatus != EstatusRelease.EnPreparacion)
        {
            throw new BusinessException("Los respaldos solo se editan mientras el release esta En Preparacion.");
        }

        var actualizado = await repositorio.EditarRespaldoAsync(new RespaldoEditar(
            command.IdRelease, command.IdRespaldo, command.Datos.IdTipoRespaldo,
            command.Datos.Descripcion.Trim()), cancellationToken);

        if (!actualizado)
        {
            throw new NotFoundException("Respaldo", command.IdRespaldo);
        }

        return Unit.Value;
    }
}

/* ---------- Lider asignado ---------- */

public record AsignarLiderCommand(int IdRelease, int? IdLiderAsignado) : IRequest<ReleaseDetalleResponse>;

public class AsignarLiderValidator : AbstractValidator<AsignarLiderCommand>
{
    public AsignarLiderValidator()
    {
        RuleFor(c => c.IdRelease).GreaterThan(0);
        RuleFor(c => c.IdLiderAsignado).GreaterThan(0)
            .When(c => c.IdLiderAsignado.HasValue)
            .WithMessage("El lider asignado no es valido.");
    }
}

/// <summary>
/// El lider responsable de la entrega se puede cambiar en cualquier estatus salvo los
/// terminales: si un release ya liberado o cancelado cambiara de responsable, la Solicitud
/// de despliegue impresa dejaria de coincidir con lo que muestra el sistema.
/// </summary>
public class AsignarLiderHandler(
    IEntregaRepository repositorio,
    IEntregaQueryService consultas,
    IVerificadorPermisos permisos) : IRequestHandler<AsignarLiderCommand, ReleaseDetalleResponse>
{
    public async Task<ReleaseDetalleResponse> Handle(
        AsignarLiderCommand command, CancellationToken cancellationToken)
    {
        var release = await repositorio.ObtenerEstadoAsync(command.IdRelease, cancellationToken)
            ?? throw new NotFoundException("Release", command.IdRelease);

        await permisos.ExigirPermisoAsync(PermisosEntregas.Crear, release.IdProyecto, cancellationToken);

        // El administrador de releases corrige el lider aun en estatus terminales
        if (release.IdEstatus is EstatusRelease.Liberado or EstatusRelease.Cancelado
            && !await permisos.TienePermisoAsync(
                PermisosEntregas.Administrador, release.IdProyecto, cancellationToken))
        {
            throw new BusinessException(
                "El lider no se puede cambiar en un release ya liberado o cancelado.");
        }

        await repositorio.AsignarLiderAsync(command.IdRelease, command.IdLiderAsignado, cancellationToken);

        return await consultas.ObtenerDetalleAsync(command.IdRelease, cancellationToken)
            ?? throw new NotFoundException("Release", command.IdRelease);
    }
}

/* ---------- Instrucciones de implementacion ---------- */

/// <summary>
/// Instructivo de despliegue en HTML enriquecido, tanto del release como de cada artefacto.
/// Es opcional: un editor "vacio" no manda cadena vacia sino marcado suelto (&lt;p&gt;&lt;/p&gt;),
/// asi que lo que queda sin texto ni imagenes se guarda como NULL en vez de ensuciar el
/// reporte impreso con un bloque en blanco.
/// </summary>
public static class InstruccionesHtml
{
    public static string? Limpiar(ISanitizadorHtml sanitizador, string? html)
    {
        if (string.IsNullOrWhiteSpace(html))
        {
            return null;
        }

        var limpio = sanitizador.Sanitizar(html);
        var soloTexto = System.Text.RegularExpressions.Regex.Replace(limpio, "<[^>]*>", string.Empty);
        var traeImagen = limpio.Contains("<img", StringComparison.OrdinalIgnoreCase);
        var traeTabla = limpio.Contains("<table", StringComparison.OrdinalIgnoreCase);

        return string.IsNullOrWhiteSpace(soloTexto) && !traeImagen && !traeTabla ? null : limpio;
    }
}

public record ActualizarInstruccionesCommand(int IdRelease, ActualizarInstruccionesRequest Datos)
    : IRequest<ReleaseDetalleResponse>;

/// <summary>
/// Instructivo de despliegue del release en HTML enriquecido (formato, tablas e imagenes
/// pegadas). Solo se edita mientras el release esta En Preparacion: a partir de En Aprobacion
/// las firmas se dan sobre un instructivo concreto -- el mismo que sale impreso en la
/// Solicitud de despliegue -- y cambiarlo despues las invalidaria en silencio, igual que
/// pasa con el contenido y los artefactos.
/// </summary>
public class ActualizarInstruccionesHandler(
    IEntregaRepository repositorio,
    IEntregaQueryService consultas,
    IArchivoRepository archivos,
    ISanitizadorHtml sanitizador,
    IVerificadorPermisos permisos) : IRequestHandler<ActualizarInstruccionesCommand, ReleaseDetalleResponse>
{
    public async Task<ReleaseDetalleResponse> Handle(
        ActualizarInstruccionesCommand command, CancellationToken cancellationToken)
    {
        var release = await repositorio.ObtenerEstadoAsync(command.IdRelease, cancellationToken)
            ?? throw new NotFoundException("Release", command.IdRelease);

        await permisos.ExigirPermisoAsync(PermisosEntregas.Crear, release.IdProyecto, cancellationToken);

        if (release.IdEstatus != EstatusRelease.EnPreparacion)
        {
            throw new BusinessException(
                "Las instrucciones de implementacion solo se editan mientras el release esta En Preparacion.");
        }

        var instrucciones = InstruccionesHtml.Limpiar(
            sanitizador, command.Datos.InstruccionesImplementacion);

        await repositorio.ActualizarInstruccionesAsync(
            command.IdRelease, instrucciones, cancellationToken);

        // Imagenes pegadas en el instructivo: se subieron en borrador y sin este vinculo el
        // job de purga las borraria por huerfanas.
        await archivos.VincularBorradoresAsync(
            "Release", command.IdRelease, ReferenciasImagenes.ObtenerGuids(instrucciones), cancellationToken);

        return await consultas.ObtenerDetalleAsync(command.IdRelease, cancellationToken)
            ?? throw new NotFoundException("Release", command.IdRelease);
    }
}

public record QuitarArtefactoCommand(int IdRelease, int IdArtefacto) : IRequest<Unit>;

/// <summary>
/// Baja de un artefacto del release. Mismo criterio que QuitarContenido: solo mientras el
/// release esta En Preparacion, porque a partir de En Aprobacion las firmas se dieron sobre
/// una lista concreta de artefactos y quitar uno la invalidaria en silencio.
/// </summary>
public class QuitarArtefactoHandler(
    IEntregaRepository repositorio,
    IVerificadorPermisos permisos) : IRequestHandler<QuitarArtefactoCommand, Unit>
{
    public async Task<Unit> Handle(QuitarArtefactoCommand command, CancellationToken cancellationToken)
    {
        var release = await repositorio.ObtenerEstadoAsync(command.IdRelease, cancellationToken)
            ?? throw new NotFoundException("Release", command.IdRelease);

        await permisos.ExigirPermisoAsync(PermisosEntregas.Crear, release.IdProyecto, cancellationToken);

        if (release.IdEstatus != EstatusRelease.EnPreparacion)
        {
            throw new BusinessException(
                "Los artefactos solo se quitan mientras el release esta En Preparacion.");
        }

        var dependiente = await repositorio.QuitarArtefactoAsync(
            command.IdRelease, command.IdArtefacto, cancellationToken);
        if (dependiente is not null)
        {
            throw new BusinessException(
                $"No se puede quitar: es el script de reversa de \"{dependiente}\". "
                + "Quita primero ese artefacto o cambiale la reversa.");
        }

        return Unit.Value;
    }
}

/* ---------- Respaldos previos al despliegue ---------- */

public record AgregarRespaldoCommand(int IdRelease, RespaldoAgregarRequest Datos) : IRequest<int>;

public class AgregarRespaldoValidator : AbstractValidator<AgregarRespaldoCommand>
{
    public AgregarRespaldoValidator()
    {
        RuleFor(c => c.IdRelease).GreaterThan(0);
        RuleFor(c => c.Datos.IdTipoRespaldo).GreaterThan(0);
        RuleFor(c => c.Datos.Descripcion)
            .NotEmpty().WithMessage("Hay que decir que se respalda (nombre o ubicacion exacta).")
            .MaximumLength(500);
    }
}

/// <summary>
/// Alta de un respaldo previo al despliegue. Misma ventana que los artefactos: solo En
/// Preparacion, porque a partir de En Aprobacion las firmas se dieron sobre una lista
/// concreta de respaldos.
/// </summary>
public class AgregarRespaldoHandler(
    IEntregaRepository repositorio,
    IVerificadorPermisos permisos) : IRequestHandler<AgregarRespaldoCommand, int>
{
    public async Task<int> Handle(AgregarRespaldoCommand command, CancellationToken cancellationToken)
    {
        var release = await repositorio.ObtenerEstadoAsync(command.IdRelease, cancellationToken)
            ?? throw new NotFoundException("Release", command.IdRelease);

        await permisos.ExigirPermisoAsync(PermisosEntregas.Crear, release.IdProyecto, cancellationToken);

        if (release.IdEstatus != EstatusRelease.EnPreparacion)
        {
            throw new BusinessException(
                "Los respaldos solo se agregan mientras el release esta En Preparacion.");
        }

        return await repositorio.AgregarRespaldoAsync(new RespaldoNuevo(
            command.IdRelease, command.Datos.IdTipoRespaldo, command.Datos.Descripcion.Trim()),
            cancellationToken);
    }
}

public record QuitarRespaldoCommand(int IdRelease, int IdRespaldo) : IRequest<Unit>;

public class QuitarRespaldoHandler(
    IEntregaRepository repositorio,
    IVerificadorPermisos permisos) : IRequestHandler<QuitarRespaldoCommand, Unit>
{
    public async Task<Unit> Handle(QuitarRespaldoCommand command, CancellationToken cancellationToken)
    {
        var release = await repositorio.ObtenerEstadoAsync(command.IdRelease, cancellationToken)
            ?? throw new NotFoundException("Release", command.IdRelease);

        await permisos.ExigirPermisoAsync(PermisosEntregas.Crear, release.IdProyecto, cancellationToken);

        if (release.IdEstatus != EstatusRelease.EnPreparacion)
        {
            throw new BusinessException(
                "Los respaldos solo se quitan mientras el release esta En Preparacion.");
        }

        var quitado = await repositorio.QuitarRespaldoAsync(
            command.IdRelease, command.IdRespaldo, cancellationToken);
        if (!quitado)
        {
            throw new NotFoundException("Respaldo del release", command.IdRespaldo);
        }

        return Unit.Value;
    }
}

/* ---------- Aprobaciones ---------- */

public record ResolverAprobacionCommand(int IdAprobacion, ResolverAprobacionRequest Datos)
    : IRequest<ReleaseDetalleResponse>;

public class ResolverAprobacionValidator : AbstractValidator<ResolverAprobacionCommand>
{
    public ResolverAprobacionValidator()
    {
        RuleFor(c => c.IdAprobacion).GreaterThan(0);
        RuleFor(c => c.Datos.Comentario).MaximumLength(500);
        RuleFor(c => c.Datos.Comentario).NotEmpty().When(c => !c.Datos.Aprobada)
            .WithMessage("Explica por que rechazas el release.");
    }
}

/// <summary>
/// Firma una aprobacion de la cadena. La firma es un hash de usuario, fecha UTC,
/// entidad y decision: verificable y no repudiable dentro del alcance interno.
/// Rechazar una aprobacion regresa el release a preparacion.
/// </summary>
public class ResolverAprobacionHandler(
    IEntregaRepository repositorio,
    IEntregaQueryService consultas,
    IMotorWorkflow motor,
    IVerificadorPermisos permisos,
    IProveedorUsuarioActual proveedorUsuario,
    AuditContext auditoria) : IRequestHandler<ResolverAprobacionCommand, ReleaseDetalleResponse>
{
    public async Task<ReleaseDetalleResponse> Handle(
        ResolverAprobacionCommand command, CancellationToken cancellationToken)
    {
        var usuario = await proveedorUsuario.ObtenerAsync(cancellationToken)
            ?? throw new ForbiddenException("La identidad actual no esta registrada como usuario de GTE.");

        var aprobacion = await repositorio.ObtenerAprobacionAsync(command.IdAprobacion, cancellationToken)
            ?? throw new NotFoundException("Aprobacion", command.IdAprobacion);

        if (aprobacion.IdEstatus != EstatusAprobacion.Pendiente)
        {
            throw new BusinessException("Esa aprobacion ya fue resuelta.");
        }

        // La aprobacion pertenece a un release: se obtiene su estado para permisos y transiciones
        var idRelease = await ObtenerIdReleaseAsync(command.IdAprobacion, cancellationToken);
        var release = await repositorio.ObtenerEstadoAsync(idRelease, cancellationToken)
            ?? throw new NotFoundException("Release", idRelease);

        await permisos.ExigirPermisoAsync(PermisosEntregas.Aprobar, release.IdProyecto, cancellationToken);

        if (release.IdEstatus != EstatusRelease.EnAprobacion)
        {
            throw new BusinessException("El release no esta en proceso de aprobacion.");
        }

        var firma = FirmaElectronica.Calcular(auditoria.Usuario, release.Folio ?? release.Version,
            aprobacion.RolAprobacion, command.Datos.Aprobada);

        await repositorio.ResolverAprobacionAsync(command.IdAprobacion, usuario.IdUsuario,
            command.Datos.Aprobada, command.Datos.Comentario, firma, cancellationToken);

        if (!command.Datos.Aprobada)
        {
            // Un rechazo devuelve el release a preparacion (descongela el contenido)
            await motor.EjecutarAccionAsync("Release", idRelease, AccionesRelease.Rechazar,
                command.Datos.Comentario, null, cancellationToken);
            await repositorio.AplicarEfectosTransicionAsync(idRelease, AccionesRelease.Rechazar, cancellationToken);

            // Invalida toda la cadena (incluida la fila recien rechazada, que ya quedo con su
            // firma/comentario/fecha escritos arriba): sin esto, un SOLICITAR_APROBACION
            // posterior no crea firmas nuevas para roles que ya tienen fila activa (Aprobada
            // o Rechazada) y la fila Rechazada, al no ser Pendiente, nunca se puede volver a
            // resolver -- el release queda atorado en En Aprobacion para siempre.
            await repositorio.InvalidarCadenaAprobacionAsync(idRelease, cancellationToken);
        }
        else
        {
            // RN-GTE-033: el release avanza cuando toda la cadena firmo
            var aprobaciones = await repositorio.ObtenerAprobacionesAsync(idRelease, cancellationToken);
            if (aprobaciones.All(a => a.IdEstatus == EstatusAprobacion.Aprobada))
            {
                await motor.EjecutarAccionAsync("Release", idRelease, AccionesRelease.Aprobar,
                    null, null, cancellationToken);
                await repositorio.AplicarEfectosTransicionAsync(idRelease, AccionesRelease.Aprobar, cancellationToken);
            }
        }

        return await consultas.ObtenerDetalleAsync(idRelease, cancellationToken)
            ?? throw new NotFoundException("Release", idRelease);
    }

    private async Task<int> ObtenerIdReleaseAsync(int idAprobacion, CancellationToken cancellationToken)
    {
        var id = await repositorio.ObtenerIdReleaseDeAprobacionAsync(idAprobacion, cancellationToken);
        return id ?? throw new NotFoundException("Release de la aprobacion", idAprobacion);
    }
}

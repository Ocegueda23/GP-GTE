using FluentValidation;
using GTE.Application.DTOs.Request.Entregas;
using GTE.Application.DTOs.Responses.Entregas;
using GTE.Application.Interfaces;
using GTE.Domain.Entregas;
using GTE.Domain.Exceptions;
using GTE.Domain.Interfaces;
using MediatR;

namespace GTE.Application.Entregas.Commands;

/* Administracion de releases: todo exige REL.Administrador y deja el motivo en bitacora. */

/* ---------- Estatus y version ---------- */

public record AdministrarReleaseCommand(int IdRelease, AdministrarReleaseRequest Datos)
    : IRequest<ReleaseDetalleResponse>;

public class AdministrarReleaseValidator : AbstractValidator<AdministrarReleaseCommand>
{
    public AdministrarReleaseValidator()
    {
        RuleFor(c => c.IdRelease).GreaterThan(0);
        RuleFor(c => c.Datos.Motivo).NotEmpty().WithMessage("Explica el motivo del ajuste.")
            .MaximumLength(500);
        RuleFor(c => c.Datos.IdEstatus).InclusiveBetween(1, 6).When(c => c.Datos.IdEstatus.HasValue);
        RuleFor(c => c.Datos.Version).MaximumLength(50)
            .Matches(@"^\d+\.\d+(\.\d+)?([-.].+)?$")
            .When(c => !string.IsNullOrWhiteSpace(c.Datos.Version))
            .WithMessage("Usa versionado semantico, por ejemplo 2.11.0.");
    }
}

public class AdministrarReleaseHandler(
    IEntregaRepository repositorio,
    IEntregaQueryService consultas,
    IVerificadorPermisos permisos) : IRequestHandler<AdministrarReleaseCommand, ReleaseDetalleResponse>
{
    public async Task<ReleaseDetalleResponse> Handle(
        AdministrarReleaseCommand command, CancellationToken cancellationToken)
    {
        var release = await repositorio.ObtenerEstadoAsync(command.IdRelease, cancellationToken)
            ?? throw new NotFoundException("Release", command.IdRelease);
        await permisos.ExigirPermisoAsync(PermisosEntregas.Administrador, release.IdProyecto, cancellationToken);

        var version = command.Datos.Version?.Trim();
        if (!string.IsNullOrEmpty(version) && version != release.Version
            && await repositorio.ExisteVersionAsync(release.IdProyecto, version, cancellationToken))
        {
            throw new ConflictException($"Ya existe un release {version} en este proyecto.");
        }

        await repositorio.AdministrarReleaseAsync(
            command.IdRelease, version, command.Datos.IdEstatus, command.Datos.Motivo.Trim(), cancellationToken);

        return await consultas.ObtenerDetalleAsync(command.IdRelease, cancellationToken)
            ?? throw new NotFoundException("Release", command.IdRelease);
    }
}

/* ---------- Despliegues ---------- */

public record CorregirDespliegueCommand(int IdRelease, int IdDespliegue, CorregirDespliegueRequest Datos)
    : IRequest<ReleaseDetalleResponse>;

public class CorregirDespliegueValidator : AbstractValidator<CorregirDespliegueCommand>
{
    public CorregirDespliegueValidator()
    {
        RuleFor(c => c.Datos.IdAmbiente).GreaterThan(0).WithMessage("El ambiente es obligatorio.");
        RuleFor(c => c.Datos.Motivo).NotEmpty().WithMessage("Explica el motivo de la correccion.")
            .MaximumLength(500);
    }
}

public class CorregirDespliegueHandler(
    IEntregaRepository repositorio,
    IEntregaQueryService consultas,
    IVerificadorPermisos permisos) : IRequestHandler<CorregirDespliegueCommand, ReleaseDetalleResponse>
{
    public async Task<ReleaseDetalleResponse> Handle(
        CorregirDespliegueCommand command, CancellationToken cancellationToken)
    {
        var release = await repositorio.ObtenerEstadoAsync(command.IdRelease, cancellationToken)
            ?? throw new NotFoundException("Release", command.IdRelease);
        await permisos.ExigirPermisoAsync(PermisosEntregas.Administrador, release.IdProyecto, cancellationToken);

        var d = command.Datos;
        var corregido = await repositorio.CorregirDespliegueAsync(
            command.IdRelease, command.IdDespliegue, d.IdAmbiente, d.FechaDespliegue, d.Bitacora,
            d.EsRollback, d.Exitoso, d.Motivo.Trim(), cancellationToken);
        if (!corregido)
        {
            throw new NotFoundException("Despliegue", command.IdDespliegue);
        }

        return await consultas.ObtenerDetalleAsync(command.IdRelease, cancellationToken)
            ?? throw new NotFoundException("Release", command.IdRelease);
    }
}

public record EliminarDespliegueCommand(int IdRelease, int IdDespliegue, string Motivo)
    : IRequest<ReleaseDetalleResponse>;

public class EliminarDespliegueValidator : AbstractValidator<EliminarDespliegueCommand>
{
    public EliminarDespliegueValidator()
    {
        RuleFor(c => c.Motivo).NotEmpty().WithMessage("Explica el motivo de la baja.").MaximumLength(500);
    }
}

public class EliminarDespliegueHandler(
    IEntregaRepository repositorio,
    IEntregaQueryService consultas,
    IVerificadorPermisos permisos) : IRequestHandler<EliminarDespliegueCommand, ReleaseDetalleResponse>
{
    public async Task<ReleaseDetalleResponse> Handle(
        EliminarDespliegueCommand command, CancellationToken cancellationToken)
    {
        var release = await repositorio.ObtenerEstadoAsync(command.IdRelease, cancellationToken)
            ?? throw new NotFoundException("Release", command.IdRelease);
        await permisos.ExigirPermisoAsync(PermisosEntregas.Administrador, release.IdProyecto, cancellationToken);

        if (!await repositorio.EliminarDespliegueAsync(
                command.IdRelease, command.IdDespliegue, command.Motivo.Trim(), cancellationToken))
        {
            throw new NotFoundException("Despliegue", command.IdDespliegue);
        }

        return await consultas.ObtenerDetalleAsync(command.IdRelease, cancellationToken)
            ?? throw new NotFoundException("Release", command.IdRelease);
    }
}

/* ---------- Borrado total ---------- */

public record EliminarReleaseCommand(int IdRelease) : IRequest<Unit>;

/// <summary>Solo un release En Preparacion se borra de la base; los demas se cancelan.</summary>
public class EliminarReleaseHandler(
    IEntregaRepository repositorio,
    IVerificadorPermisos permisos) : IRequestHandler<EliminarReleaseCommand, Unit>
{
    public async Task<Unit> Handle(EliminarReleaseCommand command, CancellationToken cancellationToken)
    {
        var release = await repositorio.ObtenerEstadoAsync(command.IdRelease, cancellationToken)
            ?? throw new NotFoundException("Release", command.IdRelease);
        await permisos.ExigirPermisoAsync(PermisosEntregas.Administrador, release.IdProyecto, cancellationToken);

        if (release.IdEstatus != EstatusRelease.EnPreparacion)
        {
            throw new BusinessException(
                "Solo se elimina de la base un release En Preparacion. Los demas se cancelan.");
        }

        await repositorio.EliminarReleaseAsync(command.IdRelease, cancellationToken);
        return Unit.Value;
    }
}

using GTE.Application.DTOs.Request.Entregas;
using GTE.Application.DTOs.Responses.Entregas;
using GTE.Application.Entregas.Commands;
using GTE.Application.Entregas.Queries;
using GTE.WebApi.Models;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace GTE.WebApi.Controllers;

/// <summary>Entregas: releases, contenido, artefactos, aprobaciones y despliegues.</summary>
[ApiController]
[Route("api/v1")]
public class ReleasesController(IMediator mediator) : ControllerBase
{
    [HttpGet("releases")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<ReleaseResponse>>>> ObtenerReleases(
        [FromQuery] int? idProyecto = null,
        [FromQuery] bool soloAbiertos = true,
        [FromQuery] int? idEstatus = null,
        [FromQuery] int? idLiderAsignado = null,
        CancellationToken cancellationToken = default)
    {
        var resultado = await mediator.Send(
            new ObtenerReleasesQuery(idProyecto, soloAbiertos, idEstatus, idLiderAsignado),
            cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<ReleaseResponse>>.Exito(resultado));
    }

    [HttpPost("releases")]
    public async Task<ActionResult<ApiResponse<ReleaseDetalleResponse>>> Crear(
        [FromBody] ReleaseCrearRequest request, CancellationToken cancellationToken)
    {
        var resultado = await mediator.Send(new CrearReleaseCommand(request), cancellationToken);
        return Ok(ApiResponse<ReleaseDetalleResponse>.Exito(resultado,
            $"Release {resultado.Version} creado ({resultado.Folio})."));
    }

    [HttpGet("releases/{id:int}")]
    public async Task<ActionResult<ApiResponse<ReleaseDetalleResponse>>> ObtenerDetalle(
        int id, CancellationToken cancellationToken)
    {
        var resultado = await mediator.Send(new ObtenerReleaseQuery(id), cancellationToken);
        return Ok(ApiResponse<ReleaseDetalleResponse>.Exito(resultado));
    }

    /// <summary>SOLICITAR_APROBACION, CANCELAR o ROLLBACK.</summary>
    [HttpPut("releases/{id:int}/estatus")]
    public async Task<ActionResult<ApiResponse<ReleaseDetalleResponse>>> CambiarEstatus(
        int id, [FromBody] CambiarEstatusReleaseRequest request, CancellationToken cancellationToken)
    {
        var resultado = await mediator.Send(
            new CambiarEstatusReleaseCommand(id, request.Accion, request.Motivo), cancellationToken);
        return Ok(ApiResponse<ReleaseDetalleResponse>.Exito(resultado, $"El release paso a {resultado.Estatus}."));
    }

    /// <summary>
    /// Lo que puede entrar al release: terminados sin release todavia, del proyecto del
    /// release o del que se indique en idProyecto.
    /// </summary>
    [HttpGet("releases/{id:int}/candidatos")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<CandidatoContenidoResponse>>>> ObtenerCandidatos(
        int id, [FromQuery] int? idProyecto, CancellationToken cancellationToken)
    {
        var resultado = await mediator.Send(
            new ObtenerCandidatosContenidoQuery(id, idProyecto), cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<CandidatoContenidoResponse>>.Exito(resultado));
    }

    /// <summary>Agrega elementos terminados y sin hallazgos pendientes al release.</summary>
    [HttpPost("releases/{id:int}/items")]
    public async Task<ActionResult<ApiResponse<ReleaseDetalleResponse>>> AgregarContenido(
        int id, [FromBody] AgregarContenidoRequest request, CancellationToken cancellationToken)
    {
        var resultado = await mediator.Send(new AgregarContenidoCommand(id, request), cancellationToken);
        return Ok(ApiResponse<ReleaseDetalleResponse>.Exito(resultado, "Contenido actualizado."));
    }

    [HttpDelete("releases/{id:int}/items/{idWorkItem:int}")]
    public async Task<ActionResult<ApiResponse<object>>> QuitarContenido(
        int id, int idWorkItem, CancellationToken cancellationToken)
    {
        await mediator.Send(new QuitarContenidoCommand(id, idWorkItem), cancellationToken);
        return Ok(ApiResponse<object>.Exito(new { }, "Elemento retirado del release."));
    }

    /// <summary>Instructivo de despliegue del release (HTML enriquecido) que se imprime en la Solicitud de despliegue.</summary>
    [HttpPut("releases/{id:int}/instrucciones")]
    public async Task<ActionResult<ApiResponse<ReleaseDetalleResponse>>> ActualizarInstrucciones(
        int id, [FromBody] ActualizarInstruccionesRequest request, CancellationToken cancellationToken)
    {
        var resultado = await mediator.Send(new ActualizarInstruccionesCommand(id, request), cancellationToken);
        return Ok(ApiResponse<ReleaseDetalleResponse>.Exito(resultado, "Instrucciones de implementacion guardadas."));
    }

    /// <summary>Lider responsable de la entrega; cuerpo con IdLiderAsignado nulo lo desasigna.</summary>
    [HttpPut("releases/{id:int}/lider")]
    public async Task<ActionResult<ApiResponse<ReleaseDetalleResponse>>> AsignarLider(
        int id, [FromBody] AsignarLiderRequest request, CancellationToken cancellationToken)
    {
        var resultado = await mediator.Send(
            new AsignarLiderCommand(id, request.IdLiderAsignado), cancellationToken);
        return Ok(ApiResponse<ReleaseDetalleResponse>.Exito(resultado,
            resultado.IdLiderAsignado.HasValue
                ? $"Lider asignado: {resultado.LiderAsignado}."
                : "Lider desasignado."));
    }

    /// <summary>Edita un artefacto del release; solo mientras esta En Preparacion.</summary>
    [HttpPut("releases/{id:int}/artefactos/{idArtefacto:int}")]
    public async Task<ActionResult<ApiResponse<object>>> EditarArtefacto(
        int id, int idArtefacto, [FromBody] ArtefactoEditarRequest request,
        CancellationToken cancellationToken)
    {
        await mediator.Send(new EditarArtefactoCommand(id, idArtefacto, request), cancellationToken);
        return Ok(ApiResponse<object>.Exito(new { }, "Artefacto actualizado."));
    }

    [HttpDelete("releases/{id:int}/artefactos/{idArtefacto:int}")]
    public async Task<ActionResult<ApiResponse<object>>> QuitarArtefacto(
        int id, int idArtefacto, CancellationToken cancellationToken)
    {
        await mediator.Send(new QuitarArtefactoCommand(id, idArtefacto), cancellationToken);
        return Ok(ApiResponse<object>.Exito(new { }, "Artefacto retirado del release."));
    }

    [HttpPost("releases/{id:int}/artefactos")]
    public async Task<ActionResult<ApiResponse<int>>> AgregarArtefacto(
        int id, [FromBody] ArtefactoAgregarRequest request, CancellationToken cancellationToken)
    {
        var idArtefacto = await mediator.Send(new AgregarArtefactoCommand(id, request), cancellationToken);
        return Ok(ApiResponse<int>.Exito(idArtefacto, "Artefacto registrado."));
    }

    /// <summary>Respaldos previos al despliegue; se exige al menos uno para mandar a aprobacion.</summary>
    [HttpPost("releases/{id:int}/respaldos")]
    public async Task<ActionResult<ApiResponse<int>>> AgregarRespaldo(
        int id, [FromBody] RespaldoAgregarRequest request, CancellationToken cancellationToken)
    {
        var idRespaldo = await mediator.Send(new AgregarRespaldoCommand(id, request), cancellationToken);
        return Ok(ApiResponse<int>.Exito(idRespaldo, "Respaldo registrado."));
    }

    /// <summary>Edita un respaldo del release; solo mientras esta En Preparacion.</summary>
    [HttpPut("releases/{id:int}/respaldos/{idRespaldo:int}")]
    public async Task<ActionResult<ApiResponse<object>>> EditarRespaldo(
        int id, int idRespaldo, [FromBody] RespaldoEditarRequest request,
        CancellationToken cancellationToken)
    {
        await mediator.Send(new EditarRespaldoCommand(id, idRespaldo, request), cancellationToken);
        return Ok(ApiResponse<object>.Exito(new { }, "Respaldo actualizado."));
    }

    [HttpDelete("releases/{id:int}/respaldos/{idRespaldo:int}")]
    public async Task<ActionResult<ApiResponse<object>>> QuitarRespaldo(
        int id, int idRespaldo, CancellationToken cancellationToken)
    {
        await mediator.Send(new QuitarRespaldoCommand(id, idRespaldo), cancellationToken);
        return Ok(ApiResponse<object>.Exito(new { }, "Respaldo retirado del release."));
    }

    /// <summary>Firma una aprobacion de la cadena; rechazar regresa el release a preparacion.</summary>
    [HttpPost("aprobaciones/{idAprobacion:int}/resolver")]
    public async Task<ActionResult<ApiResponse<ReleaseDetalleResponse>>> ResolverAprobacion(
        int idAprobacion, [FromBody] ResolverAprobacionRequest request, CancellationToken cancellationToken)
    {
        var resultado = await mediator.Send(
            new ResolverAprobacionCommand(idAprobacion, request), cancellationToken);
        return Ok(ApiResponse<ReleaseDetalleResponse>.Exito(resultado,
            request.Aprobada ? "Aprobacion firmada." : "Release rechazado y devuelto a preparacion."));
    }

    /// <summary>Registra un despliegue; en produccion exige release aprobado.</summary>
    [HttpPost("releases/{id:int}/despliegues")]
    public async Task<ActionResult<ApiResponse<ReleaseDetalleResponse>>> RegistrarDespliegue(
        int id, [FromBody] DespliegueRegistrarRequest request, CancellationToken cancellationToken)
    {
        var resultado = await mediator.Send(new RegistrarDespliegueCommand(id, request), cancellationToken);
        return Ok(ApiResponse<ReleaseDetalleResponse>.Exito(resultado,
            request.EsRollback ? "Rollback registrado." : "Despliegue registrado."));
    }

    /// <summary>Administracion (REL.Administrador): fuerza version y/o estatus con motivo.</summary>
    [HttpPut("releases/{id:int}/admin")]
    public async Task<ActionResult<ApiResponse<ReleaseDetalleResponse>>> Administrar(
        int id, [FromBody] AdministrarReleaseRequest request, CancellationToken cancellationToken)
    {
        var resultado = await mediator.Send(new AdministrarReleaseCommand(id, request), cancellationToken);
        return Ok(ApiResponse<ReleaseDetalleResponse>.Exito(resultado, "Release actualizado."));
    }

    [HttpPut("releases/{id:int}/despliegues/{idDespliegue:int}")]
    public async Task<ActionResult<ApiResponse<ReleaseDetalleResponse>>> CorregirDespliegue(
        int id, int idDespliegue, [FromBody] CorregirDespliegueRequest request,
        CancellationToken cancellationToken)
    {
        var resultado = await mediator.Send(
            new CorregirDespliegueCommand(id, idDespliegue, request), cancellationToken);
        return Ok(ApiResponse<ReleaseDetalleResponse>.Exito(resultado, "Despliegue corregido."));
    }

    [HttpPost("releases/{id:int}/despliegues/{idDespliegue:int}/baja")]
    public async Task<ActionResult<ApiResponse<ReleaseDetalleResponse>>> EliminarDespliegue(
        int id, int idDespliegue, [FromBody] MotivoRequest request, CancellationToken cancellationToken)
    {
        var resultado = await mediator.Send(
            new EliminarDespliegueCommand(id, idDespliegue, request.Motivo), cancellationToken);
        return Ok(ApiResponse<ReleaseDetalleResponse>.Exito(resultado, "Despliegue eliminado."));
    }

    /// <summary>Borra de la base un release En Preparacion (REL.Administrador).</summary>
    [HttpDelete("releases/{id:int}")]
    public async Task<ActionResult<ApiResponse<object>>> Eliminar(int id, CancellationToken cancellationToken)
    {
        await mediator.Send(new EliminarReleaseCommand(id), cancellationToken);
        return Ok(ApiResponse<object>.Exito(new { }, "Release eliminado."));
    }

    [HttpPost("releases/{id:int}/notas")]
    public async Task<ActionResult<ApiResponse<string>>> GenerarNotas(
        int id, CancellationToken cancellationToken)
    {
        var notas = await mediator.Send(new GenerarNotasCommand(id), cancellationToken);
        return Ok(ApiResponse<string>.Exito(notas, "Notas de version generadas."));
    }

    /// <summary>Paso aparte tras cerrar un sprint: que le falta a cada proyecto para no dejar nada fuera de un release.</summary>
    [HttpGet("sprints/{idSprint:int}/cobertura-release")]
    public async Task<ActionResult<ApiResponse<CoberturaReleaseSprintResponse>>> ObtenerCoberturaRelease(
        int idSprint, CancellationToken cancellationToken)
    {
        var resultado = await mediator.Send(new ObtenerCoberturaReleaseSprintQuery(idSprint), cancellationToken);
        return Ok(ApiResponse<CoberturaReleaseSprintResponse>.Exito(resultado));
    }

    /// <summary>Envia lo terminado y disponible del sprint, de un proyecto, a un release existente o nuevo.</summary>
    [HttpPost("sprints/{idSprint:int}/enviar-a-release")]
    public async Task<ActionResult<ApiResponse<ReleaseDetalleResponse>>> EnviarSprintARelease(
        int idSprint, [FromBody] EnviarSprintAReleaseRequest request, CancellationToken cancellationToken)
    {
        var resultado = await mediator.Send(new EnviarSprintAReleaseCommand(idSprint, request), cancellationToken);
        return Ok(ApiResponse<ReleaseDetalleResponse>.Exito(resultado,
            $"Contenido enviado al release {resultado.Version} ({resultado.Folio})."));
    }

    /// <summary>Cadena de aprobacion de releases configurada para el proyecto (vacia = usa el default fijo QA/Lider/Negocio).</summary>
    [HttpGet("proyectos/{idProyecto:int}/cadena-aprobacion")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<string>>>> ObtenerCadenaAprobacion(
        int idProyecto, CancellationToken cancellationToken)
    {
        var resultado = await mediator.Send(new ObtenerCadenaAprobacionQuery(idProyecto), cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<string>>.Exito(resultado));
    }

    /// <summary>Reemplaza la cadena de aprobacion del proyecto (ADM.Workflows). Lista vacia para volver al default.</summary>
    [HttpPut("proyectos/{idProyecto:int}/cadena-aprobacion")]
    public async Task<ActionResult<ApiResponse<object>>> ConfigurarCadenaAprobacion(
        int idProyecto, [FromBody] ConfigurarCadenaAprobacionRequest request, CancellationToken cancellationToken)
    {
        await mediator.Send(new ConfigurarCadenaAprobacionCommand(idProyecto, request.Roles), cancellationToken);
        return Ok(ApiResponse<object>.Exito(new { }, "Cadena de aprobacion actualizada."));
    }

    [HttpGet("ambientes/matriz")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MatrizAmbienteResponse>>>> ObtenerMatriz(
        CancellationToken cancellationToken)
    {
        var resultado = await mediator.Send(new ObtenerMatrizAmbientesQuery(), cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<MatrizAmbienteResponse>>.Exito(resultado));
    }
}

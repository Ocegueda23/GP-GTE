using GTE.Application.DTOs.Responses.WorkItems;
using GTE.Application.WorkItems.CargaMasiva;
using GTE.Domain.Exceptions;
using GTE.Domain.WorkItems;
using GTE.WebApi.Models;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace GTE.WebApi.Controllers;

/// <summary>
/// Carga masiva de work items desde Excel: plantilla descargable, validacion previa (no escribe)
/// e importacion (todo o nada). Los tres endpoints exigen WI.CargaMasiva (lo valida el handler).
/// </summary>
[ApiController]
[Route("api/v1/workitems/carga-masiva")]
public class CargaMasivaWorkItemsController(IMediator mediator) : ControllerBase
{
    private const string TipoContenidoXlsx = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    [HttpGet("plantilla")]
    public async Task<IActionResult> DescargarPlantilla(CancellationToken cancellationToken)
    {
        var contenido = await mediator.Send(new ObtenerPlantillaCargaQuery(), cancellationToken);
        return File(contenido, TipoContenidoXlsx, "Plantilla-carga-workitems.xlsx");
    }

    /// <summary>Revisa el archivo completo y reporta fila por fila. No crea nada.</summary>
    [HttpPost("validar")]
    [RequestSizeLimit(LimitesCargaMasiva.TamanoMaximoBytes + 64 * 1024)]
    public async Task<ActionResult<ApiResponse<ResultadoValidacionCargaResponse>>> Validar(
        IFormFile archivo, CancellationToken cancellationToken)
    {
        var contenido = await LeerArchivoAsync(archivo, cancellationToken);
        var resultado = await mediator.Send(new ValidarCargaMasivaCommand(contenido), cancellationToken);
        return Ok(ApiResponse<ResultadoValidacionCargaResponse>.Exito(resultado,
            resultado.PuedeImportar
                ? $"Archivo sin errores: {resultado.TotalFilas} fila(s) listas para importar."
                : "El archivo tiene errores; corrijalos antes de importar."));
    }

    /// <summary>Vuelve a validar y crea todos los work items; si una fila falla no se crea ninguno.</summary>
    [HttpPost("importar")]
    [RequestSizeLimit(LimitesCargaMasiva.TamanoMaximoBytes + 64 * 1024)]
    public async Task<ActionResult<ApiResponse<ResultadoImportacionCargaResponse>>> Importar(
        IFormFile archivo, CancellationToken cancellationToken)
    {
        var contenido = await LeerArchivoAsync(archivo, cancellationToken);
        var resultado = await mediator.Send(new ImportarCargaMasivaCommand(contenido), cancellationToken);
        return Ok(ApiResponse<ResultadoImportacionCargaResponse>.Exito(resultado,
            $"Se crearon {resultado.Creados} work item(s) con {resultado.MinutosRegistrados / 60m:0.##} horas registradas."));
    }

    /// <summary>
    /// Lee el archivo a memoria con un tope duro: el limite de RequestSizeLimit protege el body
    /// completo, y este revisa el archivo en si antes de entregarlo al comando.
    /// </summary>
    private static async Task<byte[]> LeerArchivoAsync(IFormFile? archivo, CancellationToken cancellationToken)
    {
        if (archivo is null || archivo.Length == 0)
        {
            throw new BusinessException("Seleccione el archivo de Excel a cargar.");
        }
        if (archivo.Length > LimitesCargaMasiva.TamanoMaximoBytes)
        {
            throw new BusinessException(
                $"El archivo excede {LimitesCargaMasiva.TamanoMaximoBytes / (1024 * 1024)} MB.");
        }
        if (!Path.GetExtension(archivo.FileName).Equals(".xlsx", StringComparison.OrdinalIgnoreCase))
        {
            throw new BusinessException("Solo se admiten archivos .xlsx. Descargue la plantilla y capture sobre ella.");
        }

        await using var flujo = archivo.OpenReadStream();
        using var memoria = new MemoryStream((int)archivo.Length);
        await flujo.CopyToAsync(memoria, cancellationToken);
        return memoria.ToArray();
    }
}

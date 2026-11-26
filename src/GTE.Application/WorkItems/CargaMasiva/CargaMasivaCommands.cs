using FluentValidation;
using GTE.Application.DTOs.Responses.WorkItems;
using GTE.Application.Interfaces;
using GTE.Domain.Exceptions;
using GTE.Domain.Interfaces;
using GTE.Domain.WorkItems;
using MediatR;

namespace GTE.Application.WorkItems.CargaMasiva;

/// <summary>Plantilla .xlsx con los catalogos vigentes (proyectos, tipos, prioridades, personas...).</summary>
public record ObtenerPlantillaCargaQuery : IRequest<byte[]>;

/// <summary>Valida el archivo completo y reporta fila por fila. No escribe nada.</summary>
public record ValidarCargaMasivaCommand(byte[] Contenido) : IRequest<ResultadoValidacionCargaResponse>;

/// <summary>Vuelve a validar y, solo si no hay ningun error, crea todos los work items (todo o nada).</summary>
public record ImportarCargaMasivaCommand(byte[] Contenido) : IRequest<ResultadoImportacionCargaResponse>;

public class ValidarCargaMasivaValidator : AbstractValidator<ValidarCargaMasivaCommand>
{
    public ValidarCargaMasivaValidator() => RuleFor(c => c.Contenido).ArchivoCargaValido();
}

public class ImportarCargaMasivaValidator : AbstractValidator<ImportarCargaMasivaCommand>
{
    public ImportarCargaMasivaValidator() => RuleFor(c => c.Contenido).ArchivoCargaValido();
}

internal static class ReglasArchivoCarga
{
    public static IRuleBuilderOptions<T, byte[]> ArchivoCargaValido<T>(this IRuleBuilder<T, byte[]> regla)
        => regla
            .Must(c => c is { Length: > 0 }).WithMessage("Seleccione el archivo de Excel a cargar.")
            .Must(c => c is null || c.Length <= LimitesCargaMasiva.TamanoMaximoBytes)
            .WithMessage($"El archivo excede {LimitesCargaMasiva.TamanoMaximoBytes / (1024 * 1024)} MB.");
}

internal record ProcesoCarga(
    LecturaCarga Lectura, IReadOnlyList<FilaCargaValidada> Filas, ContextoValidacionCarga? Contexto);

internal static class ProcesadorCargaMasiva
{
    /// <summary>
    /// Lectura + validacion, igual para validar y para importar: la importacion NUNCA confia en
    /// que el cliente haya validado antes, vuelve a aplicar las mismas reglas sobre el archivo.
    /// </summary>
    public static async Task<ProcesoCarga> ProcesarAsync(
        IPlantillaCargaWorkItems plantilla, ICargaMasivaQueryService consultas, byte[] contenido,
        CancellationToken cancellationToken)
    {
        var lectura = plantilla.Leer(contenido);
        if (lectura.Errores.Count > 0)
        {
            return new ProcesoCarga(lectura, [], null);
        }

        // Fechas de inicio legibles del archivo: acotan la busqueda de duplicados. Las ilegibles
        // se reportan despues, fila por fila, en el validador.
        var fechas = lectura.Filas.Where(f => f.FechaInicio is not null)
            .Select(f => DateOnly.FromDateTime(f.FechaInicio!.Value)).ToList();
        var desde = fechas.Count > 0 ? fechas.Min() : DateOnly.FromDateTime(DateTime.Today);
        var hasta = fechas.Count > 0 ? fechas.Max() : desde;

        var contexto = await consultas.ObtenerContextoAsync(desde, hasta, cancellationToken);
        var filas = ValidadorCargaMasiva.Validar(lectura.Filas, contexto, DateOnly.FromDateTime(DateTime.Today));
        return new ProcesoCarga(lectura, filas, contexto);
    }
}

public class ObtenerPlantillaCargaHandler(
    IVerificadorPermisos permisos,
    ICargaMasivaQueryService consultas,
    IPlantillaCargaWorkItems plantilla) : IRequestHandler<ObtenerPlantillaCargaQuery, byte[]>
{
    public async Task<byte[]> Handle(ObtenerPlantillaCargaQuery request, CancellationToken cancellationToken)
    {
        await permisos.ExigirPermisoAsync(PermisosWorkItem.CargaMasiva, null, cancellationToken);
        var catalogos = await consultas.ObtenerCatalogosAsync(cancellationToken);
        return plantilla.GenerarPlantilla(catalogos);
    }
}

public class ValidarCargaMasivaHandler(
    IVerificadorPermisos permisos,
    ICargaMasivaQueryService consultas,
    IPlantillaCargaWorkItems plantilla) : IRequestHandler<ValidarCargaMasivaCommand, ResultadoValidacionCargaResponse>
{
    public async Task<ResultadoValidacionCargaResponse> Handle(
        ValidarCargaMasivaCommand command, CancellationToken cancellationToken)
    {
        await permisos.ExigirPermisoAsync(PermisosWorkItem.CargaMasiva, null, cancellationToken);

        var proceso = await ProcesadorCargaMasiva.ProcesarAsync(plantilla, consultas, command.Contenido, cancellationToken);

        var filas = proceso.Filas.Select(f => new FilaCargaValidacionResponse(
            f.Cruda.NumeroFila,
            f.Cruda.Proyecto?.Trim(),
            f.Cruda.Tipo?.Trim(),
            f.Cruda.Titulo?.Trim(),
            f.Cruda.Asignado?.Trim(),
            f.Cruda.Estatus?.Trim(),
            f.Cruda.FechaInicio?.ToString("yyyy-MM-dd") ?? f.Cruda.FechaInicioOriginal,
            f.Cruda.FechaFin?.ToString("yyyy-MM-dd") ?? f.Cruda.FechaFinOriginal,
            f.Cruda.Horas,
            f.Errores)).ToList();

        var validas = proceso.Filas.Count(f => f.EsValida);
        var minutos = proceso.Filas.Where(f => f.EsValida).Sum(f => f.Plan!.Tiempos.Sum(t => t.Minutos));
        var puedeImportar = proceso.Lectura.Errores.Count == 0 && proceso.Filas.Count > 0
                            && validas == proceso.Filas.Count;

        return new ResultadoValidacionCargaResponse(
            proceso.Filas.Count, validas, proceso.Filas.Count - validas, minutos, puedeImportar,
            proceso.Lectura.Errores, filas);
    }
}

public class ImportarCargaMasivaHandler(
    IVerificadorPermisos permisos,
    ICargaMasivaQueryService consultas,
    IPlantillaCargaWorkItems plantilla,
    IWorkItemRepository repositorio,
    IGeneradorFolios folios,
    ISanitizadorHtml sanitizador) : IRequestHandler<ImportarCargaMasivaCommand, ResultadoImportacionCargaResponse>
{
    public async Task<ResultadoImportacionCargaResponse> Handle(
        ImportarCargaMasivaCommand command, CancellationToken cancellationToken)
    {
        await permisos.ExigirPermisoAsync(PermisosWorkItem.CargaMasiva, null, cancellationToken);

        var proceso = await ProcesadorCargaMasiva.ProcesarAsync(plantilla, consultas, command.Contenido, cancellationToken);

        if (proceso.Lectura.Errores.Count > 0)
        {
            throw new BusinessException(string.Join(" ", proceso.Lectura.Errores));
        }
        if (proceso.Filas.Count == 0)
        {
            throw new BusinessException("El archivo no trae filas para cargar.");
        }

        var conError = proceso.Filas.Count(f => !f.EsValida);
        if (conError > 0)
        {
            throw new BusinessException(
                $"El archivo tiene {conError} fila(s) con error; no se cargo nada. " +
                "Valide el archivo, corrija las filas marcadas y vuelva a intentarlo.");
        }

        var clavePorProyecto = proceso.Contexto!.Catalogos.Proyectos.ToDictionary(p => p.IdProyecto, p => p.Clave);

        // Los folios salen de la serie de cada proyecto, en el orden del archivo. Si la escritura
        // falla despues, esos numeros se pierden (hueco en la serie): es el mismo costo que tiene
        // cualquier alta que se revierte, y es preferible a duplicar folios.
        var lote = new List<WorkItemCargaPlan>(proceso.Filas.Count);
        foreach (var fila in proceso.Filas)
        {
            var plan = fila.Plan!;
            var folio = await folios.GenerarAsync(clavePorProyecto[plan.IdProyecto], cancellationToken: cancellationToken);
            lote.Add(plan with
            {
                Folio = folio,
                DescripcionHtml = plan.DescripcionHtml is null ? null : sanitizador.Sanitizar(plan.DescripcionHtml),
            });
        }

        var ids = await repositorio.ImportarCargaMasivaAsync(lote, cancellationToken);

        return new ResultadoImportacionCargaResponse(
            lote.Count,
            lote.Sum(p => p.Tiempos.Sum(t => t.Minutos)),
            lote.Select((p, i) => new ItemImportadoResponse(
                p.NumeroFila, p.Folio, p.Titulo, ids[i], p.IdProyecto,
                p.IdEstatusFinal == EstatusWorkItem.Terminado)).ToList());
    }
}

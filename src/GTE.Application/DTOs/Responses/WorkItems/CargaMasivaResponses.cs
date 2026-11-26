namespace GTE.Application.DTOs.Responses.WorkItems;

/// <summary>Una fila del archivo con lo que se entendio de ella y sus errores (vacio = valida).</summary>
public record FilaCargaValidacionResponse(
    int NumeroFila,
    string? Proyecto,
    string? Tipo,
    string? Titulo,
    string? Asignado,
    string? Estatus,
    string? FechaInicio,
    string? FechaFin,
    decimal? Horas,
    IReadOnlyList<string> Errores);

/// <summary>
/// Resultado de la validacion previa. No escribe nada: sirve para corregir el archivo antes de
/// importar. <see cref="PuedeImportar"/> solo es verdadero si NO hay ningun error (todo o nada).
/// </summary>
public record ResultadoValidacionCargaResponse(
    int TotalFilas,
    int FilasValidas,
    int FilasConError,
    int MinutosARegistrar,
    bool PuedeImportar,
    IReadOnlyList<string> ErroresGenerales,
    IReadOnlyList<FilaCargaValidacionResponse> Filas);

/// <summary>Un work item creado; el id, el proyecto y el estatus permiten asignarlo a un release a continuacion.</summary>
public record ItemImportadoResponse(
    int NumeroFila, string Folio, string Titulo, int IdWorkItem, int IdProyecto, bool EsTerminado);

public record ResultadoImportacionCargaResponse(
    int Creados,
    int MinutosRegistrados,
    IReadOnlyList<ItemImportadoResponse> Items);

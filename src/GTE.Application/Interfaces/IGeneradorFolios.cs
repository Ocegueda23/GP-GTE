namespace GTE.Application.Interfaces;

/// <summary>
/// Folios propios de bdsGTE (dbo.spGenerarFolio, seguro ante concurrencia).
/// La serie tipica es la clave del proyecto (GTE) o prefijo fijo (SOL).
/// </summary>
public interface IGeneradorFolios
{
    Task<string> GenerarAsync(string serie, int digitos = 4, CancellationToken cancellationToken = default);
}

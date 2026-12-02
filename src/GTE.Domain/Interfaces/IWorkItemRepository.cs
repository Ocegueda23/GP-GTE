using GTE.Domain.WorkItems;

namespace GTE.Domain.Interfaces;

/// <summary>Contrato de ESCRITURA del modulo WorkItems (la lectura vive en IWorkItemQueryService).</summary>
public interface IWorkItemRepository
{
    Task<int> CrearAsync(WorkItemNuevo datos, CancellationToken cancellationToken = default);

    Task ActualizarAsync(WorkItemEdicion datos, CancellationToken cancellationToken = default);

    Task<EstadoWorkItem?> ObtenerEstadoAsync(int idWorkItem, CancellationToken cancellationToken = default);

    /// <summary>Release Aprobado o Liberado que contiene al elemento (null si no esta congelado).</summary>
    Task<ReleaseCongelado?> ObtenerReleaseCongeladoAsync(int idWorkItem, CancellationToken cancellationToken = default);

    Task<ProyectoResumen?> ObtenerProyectoAsync(int idProyecto, CancellationToken cancellationToken = default);

    Task<UsuarioResumen?> ObtenerUsuarioAsync(int idUsuario, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ids de los usuarios activos que tienen el permiso en el proyecto, con el mismo criterio
    /// que IVerificadorPermisos: rol global (sin proyecto) o acotado a ese proyecto.
    /// </summary>
    Task<IReadOnlyList<int>> ObtenerUsuariosConPermisoAsync(
        string clavePermiso, int idProyecto, CancellationToken cancellationToken = default);

    /// <summary>RN-GTE-015: minutos y puntos de presupuesto segun matriz complejidad x nivel (null si no hay fila).</summary>
    Task<PresupuestoMatriz?> ObtenerPresupuestoMatrizAsync(int idComplejidad, int idNivel, CancellationToken cancellationToken = default);

    /// <summary>Complejidad activa de menor Orden, para flujos de creacion sin captura humana
    /// de complejidad (null solo si el catalogo esta vacio).</summary>
    Task<int?> ObtenerComplejidadPorDefectoAsync(CancellationToken cancellationToken = default);

    /// <summary>RN-GTE-008: el otro item En Proceso del asignado (null si no hay).</summary>
    Task<int?> ObtenerItemEnProcesoDeAsignadoAsync(int idAsignado, int idExcluido, CancellationToken cancellationToken = default);

    /// <summary>RN-GTE-010: avance registrado y revisiones que bloquean el cierre.</summary>
    Task<ValidacionCierre> ObtenerValidacionCierreAsync(int idWorkItem, CancellationToken cancellationToken = default);

    /// <summary>Efectos posteriores a una transicion exitosa (fechas, auditoria de movimiento, bitacora).</summary>
    Task AplicarEfectosTransicionAsync(int idWorkItem, string accion, CancellationToken cancellationToken = default);

    /// <summary>
    /// Carga masiva: crea todos los work items del lote (con su historial de estatus y su
    /// tiempo registrado) en UNA transaccion; si algo falla no queda ninguno. Devuelve los
    /// IdWorkItem en el mismo orden del lote.
    /// </summary>
    Task<IReadOnlyList<int>> ImportarCargaMasivaAsync(
        IReadOnlyList<WorkItemCargaPlan> lote, CancellationToken cancellationToken = default);

    Task<int> RegistrarTiempoAsync(
        int idWorkItem,
        int idUsuario,
        DateOnly fecha,
        int minutos,
        string? descripcion,
        CancellationToken cancellationToken = default);
}

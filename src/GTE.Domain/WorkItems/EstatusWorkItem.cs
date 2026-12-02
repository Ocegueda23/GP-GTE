namespace GTE.Domain.WorkItems;

/// <summary>
/// IDs de dbo.tblEstatusWorkItem. CONTRATO del motor de workflow
/// (seeds del script 01): no cambiar sin coordinar BD + transiciones.
/// </summary>
public static class EstatusWorkItem
{
    public const int Pendiente = 1;
    public const int EnProceso = 2;
    public const int EnPruebas = 3;
    public const int Correccion = 4;
    public const int Suspendido = 5;
    public const int Terminado = 6;
    public const int Cancelado = 7;
}

/// <summary>Acciones del grafo del proceso WorkItem (dbo.tblTransicion).</summary>
public static class AccionesWorkItem
{
    public const string Iniciar = "INICIAR";
    public const string Reanudar = "REANUDAR";
    public const string Suspender = "SUSPENDER";
    public const string EnviarPruebas = "ENVIAR_PRUEBAS";
    public const string RechazarQa = "RECHAZAR_QA";
    public const string Terminar = "TERMINAR";
    public const string Revertir = "REVERTIR";
    public const string Cancelar = "CANCELAR";
}

/// <summary>Claves de permisos del modulo (dbo.tblPermiso).</summary>
public static class PermisosWorkItem
{
    public const string Crear = "WI.Crear";
    public const string Editar = "WI.Editar";
    public const string Eliminar = "WI.Eliminar";
    public const string ModificarCompromiso = "WI.ModificarCompromiso";
    public const string ModificarTerminado = "WI.ModificarTerminado";
    public const string ModificarAjeno = "WI.ModificarAjeno";
    public const string TerminarMantenimiento = "WI.TerminarMantenimiento";
    public const string ModificarComplejidad = "WI.ModificarComplejidad";
    public const string ModificarTiempo = "WI.ModificarTiempo";

    /// <summary>Bypass acotado (solo Administrador): omite ownership y el gate de cierre (RN-GTE-010).</summary>
    public const string OmitirValidacionCierre = "WI.OmitirValidacionCierre";

    /// <summary>Aprobar (TERMINAR) o rechazar (RECHAZAR_QA) la fase de pruebas, desde En Pruebas.</summary>
    public const string AprobarPruebas = "WI.AprobarPruebas";

    /// <summary>
    /// Aprobar o rechazar las pruebas del PROPIO elemento. Por defecto nadie puede revisar su
    /// propio trabajo; este permiso levanta esa regla de forma acotada, para equipos de una
    /// sola persona o cuando no hay un segundo revisor disponible. Se exige ADEMAS de
    /// <see cref="AprobarPruebas"/>, no en su lugar.
    /// </summary>
    public const string AprobarPropio = "WI.AprobarPropio";

    /// <summary>Crear un WorkItem en un proyecto marcado tblProyecto.Administrado.</summary>
    public const string CrearEnAdministrado = "WI.CrearEnAdministrado";

    /// <summary>Cancelar (= "eliminar") un WorkItem en un proyecto marcado tblProyecto.Administrado. Se exige ADEMAS de Eliminar.</summary>
    public const string EliminarEnAdministrado = "WI.EliminarEnAdministrado";

    /// <summary>Terminar un WorkItem de proyecto categoria Desarrollo sin pasar por En Pruebas.</summary>
    public const string SaltarPruebas = "WI.SaltarPruebas";

    /// <summary>
    /// Cargar work items historicos desde Excel (fechas de inicio/fin y horas ya trabajadas).
    /// Es una via que escribe estatus y fechas directo, sin pasar por el motor de workflow,
    /// por eso solo se siembra al rol Administrador y se asigna a mano a quien lo necesite.
    /// </summary>
    public const string CargaMasiva = "WI.CargaMasiva";
}

/// <summary>IDs de dbo.tblCategoriaProyecto (seed del script 01).</summary>
public static class CategoriasProyecto
{
    public const int Desarrollo = 1;
    public const int TI = 2;
    public const int Mantenimiento = 3;
}

/// <summary>IDs de dbo.tblTipoWorkItem (contrato de seeds del script 01).</summary>
public static class TiposWorkItem
{
    public const int Epica = 1;
    public const int Feature = 2;
    public const int Historia = 3;
    public const int Tarea = 4;
    public const int Bug = 5;
    public const int Cambio = 6;
    public const int Mejora = 7;
    public const int Soporte = 8;

    /// <summary>Mismo valor que <see cref="GTE.Domain.Operacion.EstatusIncidente.IdTipoWorkItemCorreccion"/>.</summary>
    public const int Correccion = 9;
}

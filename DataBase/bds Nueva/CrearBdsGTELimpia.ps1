<#
  Script:      CrearBdsGTELimpia.ps1
  Autor:       Ana Viramontes
  Fecha:       2026-10-19
  Descripcion: Crea una bdsGTE LIMPIA (solo esquema + semillas de contrato, sin
               datos migrados del GT) corriendo en orden los scripts idempotentes de
               C:\CODE\GTE\DataBase\Scripts con sqlcmd. Se detiene en el primer error.

  Se OMITEN a proposito (no aplican a una base limpia):
    - 02_Libera/02..05  Migracion B3 desde bdsApollo (solo datos, sin esquema).
    - 02_Libera/06      Backfill de MinutosLaborales de filas migradas.
    - 02_Libera/24      Corrige Clave de proyectos migrados.
    - 13_Scripts/01     Corrige jefe de usuarios migrados.
    - Carpeta Migracion (duplicado de lo anterior).
  Se dejan para correr A MANO (hay que editar @Password antes):
    - 01_Libera/01_2026-08-01_SCRIPT_bdsGTE_UsuarioServicio.sql  (login svc_gte)
    - 02_Libera/32_2026-08-13_SCRIPT_bdsGTE_UsuarioSoloLecturaBI.sql (login BI)

  Uso:
    .\CrearBdsGTELimpia.ps1 -Servidor "(localdb)\MSSQLLocalDB"
    .\CrearBdsGTELimpia.ps1 -Servidor "SERVIDOR\INSTANCIA" -Recrear   # borra la bdsGTE existente primero
    .\CrearBdsGTELimpia.ps1 -Servidor "SERVIDOR" -Usuario sa          # auth SQL (pide contrasena)
#>
param(
    [Parameter(Mandatory = $true)] [string] $Servidor,
    [string] $Usuario,
    [switch] $Recrear,
    [string] $RutaScripts = "C:\CODE\GTE\DataBase\Scripts"
)

$ErrorActionPreference = "Stop"

# Orden real de ejecucion (el nombre del archivo NO basta: en 01_Libera los 01_ fechados
# son tandas posteriores a la inicial 01-10 y van despues de 09).
$orden = @(
    "01_Libera\01_2026-07-30_SCRIPT_bdsGTE_Catalogos.sql",
    "01_Libera\02_2026-07-30_SCRIPT_bdsGTE_Administracion.sql",
    "01_Libera\03_2026-07-30_SCRIPT_bdsGTE_Portafolio.sql",
    "01_Libera\04_2026-07-30_SCRIPT_bdsGTE_Nucleo.sql",
    "01_Libera\05_2026-07-30_SCRIPT_bdsGTE_DesarrolloQaReleases.sql",
    "01_Libera\06_2026-07-30_SCRIPT_bdsGTE_OperacionSoporte.sql",
    "01_Libera\07_2026-07-30_SCRIPT_bdsGTE_Transversales.sql",
    "01_Libera\08_2026-07-30_SCRIPT_bdsGTE_Programables.sql",
    "01_Libera\09_2026-07-30_INSERT_bdsGTE_Procesos.sql",
    "01_Libera\01_2026-07-30_INSERT_bdsGTE_TransicionesYEtiquetas.sql",
    "01_Libera\01_2026-07-31_INSERT_bdsGTE_EtiquetasRelease.sql",
    "01_Libera\01_2026-08-01_SCRIPT_bdsGTE_Autenticacion.sql",
    "01_Libera\11_2026-07-30_Insert_usuarioAdministrador.sql",

    "02_Libera\01_2026-08-01_ALTER_tblWorkItem.sql",
    "02_Libera\12_2026-08-02_INSERT_bdsGTE_TicketsConfig.sql",
    "02_Libera\13_2026-08-02_INSERT_bdsGTE_IncidentesConfig.sql",
    "02_Libera\14_2026-08-02_INSERT_bdsGTE_PermisoOmitirValidacionCierre.sql",
    "02_Libera\14_2026-08-02_SCRIPT_bdsGTE_PortafolioConfig.sql",
    "02_Libera\15_2026-08-02_INSERT_bdsGTE_PermisoAprobarPruebas.sql",
    "02_Libera\16_2026-08-03_ALTER_tblTicket.sql",
    "02_Libera\17_2026-08-03_ALTER_tblUsuarioSolicitante.sql",
    "02_Libera\18_2026-08-03_ALTER_tblLocacion.sql",
    "02_Libera\19_2026-08-03_SCRIPT_bdsGTE_CatalogosSoporteAdicionales.sql",
    "02_Libera\20_2026-08-03_ALTER_tblTicket_UsuarioSolicitanteLocacion.sql",
    "02_Libera\21_2026-08-03_ALTER_tblSolicitud_tblWorkItem_UsuarioSolicitante.sql",
    "02_Libera\22_2026-08-04_ALTER_tblProyecto.sql",
    "02_Libera\23_2026-08-04_INSERT_bdsGTE_PermisosAdministradoYPruebas.sql",
    "02_Libera\25_2026-08-06_INSERT_bdsGTE_TransicionReabrirRelease.sql",
    "02_Libera\26_2026-08-07_INSERT_bdsGTE_PermisoDashboardDepartamento.sql",
    "02_Libera\27_2026-08-07_SCRIPT_bdsGTE_vwBandejaTrabajoAjustes.sql",
    "02_Libera\28_2026-08-07_UPDATE_tblTransicionConfig_EsperarUsuario.sql",
    "02_Libera\29_2026-08-12_INSERT_bdsGTE_PermisoActividadUsuarios.sql",
    "02_Libera\30_2026-08-12_SCRIPT_bdsGTE_DashboardLayoutUsuario.sql",
    "02_Libera\31_2026-08-13_INSERT_bdsGTE_PermisosReportes.sql",
    "02_Libera\33_2026-08-13_SCRIPT_bdsGTE_VistasBI.sql",
    "02_Libera\34_2026-08-21_ALTER_tblWorkItem_Severidad.sql",
    "02_Libera\35_2026-08-21_SCRIPT_bdsGTE_CalidadWorkItemCentrica.sql",
    "02_Libera\36_2026-08-22_INSERT_bdsGTE_PermisosSprintYReversa.sql",
    "02_Libera\37_2026-08-22_SCRIPT_bdsGTE_CatalogoGenerico.sql",
    "02_Libera\38_2026-08-22_SCRIPT_bdsGTE_CatalogoGenericoCifrado.sql",
    "02_Libera\39_2026-08-24_INSERT_bdsGTE_ComplejidadSeed.sql",
    "02_Libera\40_2026-08-24_SCRIPT_bdsGTE_BitacoraSuplantacion.sql",
    "02_Libera\41_2026-08-24_SCRIPT_bdsGTE_CadenaAprobacionProyecto.sql",
    "02_Libera\42_2026-08-23_SCRIPT_bdsGTE_BaseConocimiento.sql",
    "02_Libera\43_2026-08-24_SCRIPT_bdsGTE_CatalogoReglasNegocio.sql",
    "02_Libera\44_2026-08-24_INSERT_bdsGTE_ReglasNegocioGTE.sql",
    "02_Libera\45_2026-08-24_UPDATE_bdsGTE_RenumeraReglasGTE.sql",

    "03_Scripts\01_2026-08-27_SCRIPT_bdsGTE_AyudaCentroMando.sql",
    "03_Scripts\02_2026-08-27_SCRIPT_bdsGTE_CentroMandoEsquema.sql",
    "03_Scripts\03_2026-08-27_ALTER_bdsGTE_InstruccionesImplementacion.sql",
    "03_Scripts\03_2026-08-27_SCRIPT_bdsGTE_CentroMandoCatalogo.sql",
    "03_Scripts\04_2026-08-27_SCRIPT_bdsGTE_EquipoAmbito.sql",
    "04_Scripts\01_2026-08-27_SCRIPT_bdsGTE_ReleaseRespaldo.sql",
    "04_Scripts\02_2026-08-27_ALTER_bdsGTE_RevisionNoEsError.sql",
    "04_Scripts\03_2026-08-27_INSERT_bdsGTE_PermisoConocimientoEliminar.sql",
    "05_Scripts\01_2026-08-27_INSERT_bdsGTE_PermisoAusencias.sql",
    "06_Scripts\01_2026-08-28_SCRIPT_bdsGTE_NotasVersion.sql",
    "06_Scripts\01_2026-08-31_INSERT_bdsGTE_PermisoAutorizarRelease.sql",
    "06_Scripts\02_2026-08-28_INSERT_bdsGTE_NotasVersionHistoricas.sql",
    "06_Scripts\02_2026-08-31_INSERT_bdsGTE_TransicionAutorizarRelease.sql",
    "06_Scripts\03_2026-08-31_INSERT_bdsGTE_EstatusAprobacionOmitida.sql",
    "07_Scripts\01_2026-08-28_INSERT_bdsGTE_PermisoAprobarPropio.sql",
    "08_Scripts\01_2026-09-02_ALTER_tblRelease.sql",
    "08_Scripts\02_2026-09-02_ALTER_tblReleaseArtefacto.sql",
    "09_Scripts\01_2026-09-02_ALTER_tblSprint.sql",
    "10_Scripts\01_2026-09-02_SCRIPT_bdsGTE_vwBandejaTrabajoFolioSprint.sql",
    "10_Scripts\02_2026-09-02_UPDATE_tblSprint_FolioRetroactivo.sql",
    "11_Scripts\01_2026-09-04_INSERT_tblTableroColumna_Suspendido.sql",
    "12_Scripts\01_2026-09-09_SCRIPT_bdsGTE_CategoriaIncidente.sql",
    "14_Scripts\01_2026-09-28_INSERT_bdsGTE_NotaVersion1_26_1.sql",
    "15_Scripts\01_2026-10-07_UPDATE_tblTransicionConfig_EtiquetaCorregir.sql",

    "01_Libera\10_2026-07-30_SCRIPT_bdsGTE_Verificacion.sql"
)

# Argumentos de conexion: -I (QUOTED_IDENTIFIER ON, lo piden los indices filtrados),
# -b (codigo de salida <> 0 ante error), -f 65001 (UTF-8).
$conexion = @("-S", $Servidor, "-I", "-b", "-f", "65001")
if ($Usuario) {
    $sec = Read-Host -AsSecureString "Contrasena de $Usuario"
    $plano = [Runtime.InteropServices.Marshal]::PtrToStringAuto(
        [Runtime.InteropServices.Marshal]::SecureStringToBSTR($sec))
    $conexion += @("-U", $Usuario, "-P", $plano)
} else {
    $conexion += "-E"
}

# Validar que todos los archivos existan antes de tocar nada.
$faltantes = $orden | Where-Object { -not (Test-Path (Join-Path $RutaScripts $_)) }
if ($faltantes) {
    Write-Host "FALTAN scripts, no se ejecuto nada:" -ForegroundColor Red
    $faltantes | ForEach-Object { Write-Host "  $_" }
    exit 1
}

if ($Recrear) {
    Write-Host "Se va a BORRAR la base bdsGTE de $Servidor (no se puede deshacer)." -ForegroundColor Yellow
    $conf = Read-Host "Escribe el nombre del servidor para confirmar"
    if ($conf -ne $Servidor) { Write-Host "Cancelado."; exit 1 }
    $drop = "IF DB_ID(N'bdsGTE') IS NOT NULL BEGIN ALTER DATABASE [bdsGTE] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [bdsGTE]; PRINT 'OK: bdsGTE eliminada' END ELSE PRINT 'SKIP: bdsGTE no existe'"
    & sqlcmd @conexion -d master -Q $drop
    if ($LASTEXITCODE -ne 0) { Write-Host "Fallo el DROP de bdsGTE." -ForegroundColor Red; exit 1 }
} else {
    # Sin -Recrear no se toca una base existente: "limpia" exige que no exista.
    $existe = & sqlcmd @conexion -d master -h -1 -W -Q "SET NOCOUNT ON; SELECT CASE WHEN DB_ID(N'bdsGTE') IS NULL THEN 0 ELSE 1 END"
    if ($LASTEXITCODE -ne 0) { Write-Host "No se pudo conectar a $Servidor." -ForegroundColor Red; exit 1 }
    if (($existe | Select-Object -First 1).Trim() -eq "1") {
        Write-Host "bdsGTE ya existe en $Servidor. Usa -Recrear para borrarla y crearla limpia." -ForegroundColor Yellow
        exit 1
    }
}

$bitacora = Join-Path $PSScriptRoot ("CrearBdsGTELimpia_{0:yyyyMMdd_HHmmss}.log" -f (Get-Date))
$n = 0
foreach ($rel in $orden) {
    $n++
    $archivo = Join-Path $RutaScripts $rel
    Write-Host ("[{0,2}/{1}] {2}" -f $n, $orden.Count, $rel) -ForegroundColor Cyan
    "===== $rel" | Out-File $bitacora -Append -Encoding utf8
    $salida = & sqlcmd @conexion -i $archivo 2>&1
    $codigo = $LASTEXITCODE
    $salida | Out-File $bitacora -Append -Encoding utf8
    if ($codigo -ne 0) {
        $salida | Select-Object -Last 15 | ForEach-Object { Write-Host "    $_" -ForegroundColor Red }
        Write-Host "ERROR en $rel (codigo $codigo). Se detuvo la ejecucion. Bitacora: $bitacora" -ForegroundColor Red
        exit $codigo
    }
}

$salida | Where-Object { $_ -match "FALTA|EXITOSA" } | ForEach-Object { Write-Host "    $_" }
Write-Host "Listo: bdsGTE limpia creada en $Servidor. Bitacora completa: $bitacora" -ForegroundColor Green
Write-Host "Pendiente a mano: UsuarioServicio (svc_gte) y, si aplica, UsuarioSoloLecturaBI -- editar @Password antes." -ForegroundColor Yellow

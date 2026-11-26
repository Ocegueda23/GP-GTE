USE [bdsGTE]
GO
SET QUOTED_IDENTIFIER ON
SET ANSI_NULLS ON
GO
SET XACT_ABORT ON
BEGIN TRANSACTION
/* =====================================================================
   Script:      05_2026-11-03_INSERT_tblPermiso_WICargaMasiva.sql
   Autor:       Ana Viramontes
   Descripcion: Permiso WI.CargaMasiva: habilita la opcion "Carga de work
                items" (plantilla de Excel, validacion e importacion de
                work items historicos con fechas de inicio/fin y horas).
                Se siembra solo para el rol Administrador; el equipo lo
                asigna a otros roles desde Administracion > Roles.
                La carga escribe estatus y fechas directo (no pasa por
                spCambiarEstatus), por eso NO se reparte por defecto.
   Requiere:    01, 02 (tblRol, tblPermiso, tblRolPermiso) aplicados.
   Idempotente: si el permiso o la asignacion ya existen, no hace nada.
   ===================================================================== */
BEGIN TRY

    INSERT INTO dbo.tblPermiso (Clave, Modulo, Descripcion, UsuarioRegistro)
    SELECT v.Clave, v.Modulo, v.Descripcion, N'script-despliegue'
    FROM (VALUES
        (N'WI.CargaMasiva', N'WorkItems',
         N'Cargar work items desde Excel (fechas de inicio/fin y horas trabajadas)')
        ) v(Clave, Modulo, Descripcion)
    WHERE NOT EXISTS (SELECT 1 FROM dbo.tblPermiso p WHERE p.Clave = v.Clave)
    PRINT 'OK: permiso WI.CargaMasiva sembrado (' + CAST(@@ROWCOUNT AS NVARCHAR(10)) + ' filas)'

    INSERT INTO dbo.tblRolPermiso (IdRol, IdPermiso, UsuarioRegistro)
    SELECT r.IdRol, p.IdPermiso, N'script-despliegue'
    FROM dbo.tblRol r
    CROSS JOIN dbo.tblPermiso p
    WHERE r.Nombre = N'Administrador'
      AND p.Clave = N'WI.CargaMasiva'
      AND NOT EXISTS (SELECT 1 FROM dbo.tblRolPermiso rp
                      WHERE rp.IdRol = r.IdRol AND rp.IdPermiso = p.IdPermiso)
    PRINT 'OK: WI.CargaMasiva asignado al rol Administrador (' + CAST(@@ROWCOUNT AS NVARCHAR(10)) + ' filas)'

    COMMIT TRANSACTION
    PRINT '===== Script ejecutado correctamente ====='
END TRY
BEGIN CATCH
    ROLLBACK TRANSACTION
    PRINT '===== ERROR - Se hizo ROLLBACK ====='
    PRINT 'Mensaje : ' + ERROR_MESSAGE()
    PRINT 'Linea   : ' + CAST(ERROR_LINE()   AS NVARCHAR(10))
    PRINT 'Numero  : ' + CAST(ERROR_NUMBER() AS NVARCHAR(10))
END CATCH
GO

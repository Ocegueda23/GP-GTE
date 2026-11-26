USE [bdsGTE]
GO
SET QUOTED_IDENTIFIER ON
SET ANSI_NULLS ON
GO
SET XACT_ABORT ON
BEGIN TRANSACTION
/* =====================================================================
   Script:      01_2026-11-25_INSERT_bdsGTE_NotaVersion1_29_0.sql
   Autor:       Equipo GTE
   Version:     1.0.0
   Descripcion: Nota de version 1.29.0.0: la carga de work items admite el
                estatus Pendiente y permite asignar lo cargado a un release,
                y se libera el reporte R19 (Estado de proyectos).

                Los tres renglones entran como Mejora, coherente con que
                solo subiera el segundo digito de la version.

                Redactado en voz de usuario final (lo que ve al hacer click
                en el sello de version).

                Entra como BORRADOR (Publicada = 0) a proposito: publicar la
                nota la pone frente a toda la empresa, y esa decision es de
                quien libera. Al final esta el UPDATE para publicarla, o se
                hace desde Administracion / Notas de version.
   Requiere:    06_Scripts/01_2026-08-28_SCRIPT_bdsGTE_NotasVersion.sql aplicado.
   Idempotente: si la nota o sus renglones ya existen, no los duplica.
   ===================================================================== */
BEGIN TRY

    DECLARE @Version NVARCHAR(20) = N'1.29.0.0'
    DECLARE @Fecha   DATE         = '2026-11-25'
    DECLARE @Mejora  INT          = 2   -- tblTipoCambioVersion: 1 Proyecto, 2 Mejora, 3 Defecto

    DECLARE @Datos TABLE
    (
        IdTipoCambio INT           NOT NULL,
        Modulo       NVARCHAR(100) NULL,
        Descripcion  NVARCHAR(500) NOT NULL,
        Orden        INT           NOT NULL
    )

    INSERT INTO @Datos (IdTipoCambio, Modulo, Descripcion, Orden)
    VALUES
    (@Mejora, N'Carga de work items',
        N'La plantilla de carga ahora acepta el estatus Pendiente ademas de Terminado. Un work item Pendiente no necesita fecha fin ni horas ni resultado, y ya no existe el estatus En Proceso en la carga.', 0),
    (@Mejora, N'Carga de work items',
        N'Despues de importar, puedes asignar los work items terminados de la carga a un release En Preparacion sin salir de la pantalla.', 1),
    (@Mejora, N'Reportes',
        N'Nuevo reporte R19 Estado de proyectos: un renglon por proyecto con semaforo y el motivo escrito, avance contra calendario, horas contra presupuesto, bugs, riesgos, entregas y ultima actividad. Los proyectos de mantenimiento van en una seccion aparte y se puede exportar a Excel.', 2)

    /* ---------- Encabezado ---------- */
    INSERT INTO dbo.tblNotaVersion (Version, FechaLiberacion, Resumen, Publicada, UsuarioRegistro, Activo)
    SELECT @Version, @Fecha,
           N'Carga de work items con estatus Pendiente y asignacion a release, y nuevo reporte de estado de proyectos.',
           0,                       -- borrador: publicar al liberar
           N'script-despliegue',
           1
    WHERE NOT EXISTS (SELECT 1 FROM dbo.tblNotaVersion n WHERE n.Version = @Version)
    PRINT 'OK: encabezado de la nota de version 1.29.0.0'

    /* ---------- Detalle ---------- */
    INSERT INTO dbo.tblNotaVersionDetalle
        (IdNotaVersion, IdTipoCambioVersion, Modulo, Descripcion, Orden, UsuarioRegistro, Activo)
    SELECT n.IdNotaVersion, d.IdTipoCambio, d.Modulo, d.Descripcion, d.Orden, N'script-despliegue', 1
    FROM @Datos d
    INNER JOIN dbo.tblNotaVersion n ON n.Version = @Version
    WHERE NOT EXISTS (SELECT 1 FROM dbo.tblNotaVersionDetalle det
                      WHERE det.IdNotaVersion = n.IdNotaVersion
                        AND det.Descripcion   = d.Descripcion)
    PRINT 'OK: detalle de la nota de version 1.29.0.0'

    SELECT n.Version, n.FechaLiberacion,
           CASE WHEN n.Publicada = 1 THEN 'Publicada' ELSE 'Borrador' END AS Estado,
           COUNT(det.IdNotaVersionDetalle) AS Renglones
    FROM dbo.tblNotaVersion n
    LEFT JOIN dbo.tblNotaVersionDetalle det ON det.IdNotaVersion = n.IdNotaVersion AND det.Activo = 1
    WHERE n.Activo = 1 AND n.Version = @Version
    GROUP BY n.Version, n.FechaLiberacion, n.Publicada

    COMMIT TRANSACTION
    PRINT '===== Script ejecutado correctamente ====='
    PRINT 'La nota quedo como BORRADOR. Publicala desde Administracion /'
    PRINT 'Notas de version, o corriendo:'
    PRINT '    UPDATE dbo.tblNotaVersion SET Publicada = 1 WHERE Version = N''1.29.0.0'''
END TRY
BEGIN CATCH
    ROLLBACK TRANSACTION
    PRINT '===== ERROR - Se hizo ROLLBACK ====='
    PRINT 'Mensaje : ' + ERROR_MESSAGE()
    PRINT 'Linea   : ' + CAST(ERROR_LINE()   AS NVARCHAR(10))
    PRINT 'Numero  : ' + CAST(ERROR_NUMBER() AS NVARCHAR(10))
END CATCH
GO

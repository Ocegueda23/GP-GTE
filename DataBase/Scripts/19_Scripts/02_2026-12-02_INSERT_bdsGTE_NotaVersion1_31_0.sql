USE [bdsGTE]
GO
SET QUOTED_IDENTIFIER ON
SET ANSI_NULLS ON
GO
SET XACT_ABORT ON
BEGIN TRANSACTION
/* =====================================================================
   Script:      02_2026-12-02_INSERT_bdsGTE_NotaVersion1_31_0.sql
   Autor:       Equipo GTE
   Version:     1.0.0
   Descripcion: Nota de version 1.31.0.0: administracion de releases
                (REL.Administrador), fecha compromiso configurable por proyecto,
                notificaciones paginadas y tickets mas agiles.

                Los renglones entran como Mejora, coherente con que solo
                subiera el segundo digito de la version.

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

    DECLARE @Version NVARCHAR(20) = N'1.31.0.0'
    DECLARE @Fecha   DATE         = '2026-12-02'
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
    (@Mejora, N'Releases',
        N'Quien tiene el acceso REL.Administrador ve el boton Administrar en el detalle del release: cambia estatus, version y lider, cancela, corrige o elimina despliegues y, si el release sigue En Preparacion, lo borra por completo. Cada ajuste pide un motivo y queda en la bitacora.', 0),
    (@Mejora, N'Proyectos',
        N'Un proyecto puede exigir fecha compromiso al crear actividades; se configura en Administracion > Proyectos.', 1),
    (@Mejora, N'Notificaciones',
        N'La campana muestra las ultimas 5 pendientes con el total real, y hay una pantalla de notificaciones con paginacion y filtro Pendientes / Todas.', 2),
    (@Mejora, N'Tickets',
        N'Capturar un ticket nuevo y buscar en la lista ya no se traba cuando hay cientos de tickets.', 3)

    /* ---------- Encabezado ---------- */
    INSERT INTO dbo.tblNotaVersion (Version, FechaLiberacion, Resumen, Publicada, UsuarioRegistro, Activo)
    SELECT @Version, @Fecha,
           N'Administracion de releases, fecha compromiso configurable por proyecto, notificaciones paginadas y tickets mas agiles.',
           0,                       -- borrador: publicar al liberar
           N'script-despliegue',
           1
    WHERE NOT EXISTS (SELECT 1 FROM dbo.tblNotaVersion n WHERE n.Version = @Version)
    PRINT 'OK: encabezado de la nota de version 1.31.0.0'

    /* ---------- Detalle ---------- */
    INSERT INTO dbo.tblNotaVersionDetalle
        (IdNotaVersion, IdTipoCambioVersion, Modulo, Descripcion, Orden, UsuarioRegistro, Activo)
    SELECT n.IdNotaVersion, d.IdTipoCambio, d.Modulo, d.Descripcion, d.Orden, N'script-despliegue', 1
    FROM @Datos d
    INNER JOIN dbo.tblNotaVersion n ON n.Version = @Version
    WHERE NOT EXISTS (SELECT 1 FROM dbo.tblNotaVersionDetalle det
                      WHERE det.IdNotaVersion = n.IdNotaVersion
                        AND det.Descripcion   = d.Descripcion)
    PRINT 'OK: detalle de la nota de version 1.31.0.0'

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
    PRINT '    UPDATE dbo.tblNotaVersion SET Publicada = 1 WHERE Version = N''1.31.0.0'''
END TRY
BEGIN CATCH
    ROLLBACK TRANSACTION
    PRINT '===== ERROR - Se hizo ROLLBACK ====='
    PRINT 'Mensaje : ' + ERROR_MESSAGE()
    PRINT 'Linea   : ' + CAST(ERROR_LINE()   AS NVARCHAR(10))
    PRINT 'Numero  : ' + CAST(ERROR_NUMBER() AS NVARCHAR(10))
END CATCH
GO

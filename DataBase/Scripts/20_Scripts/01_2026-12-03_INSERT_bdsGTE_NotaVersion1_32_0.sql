USE [bdsGTE]
GO
SET QUOTED_IDENTIFIER ON
SET ANSI_NULLS ON
GO
SET XACT_ABORT ON
BEGIN TRANSACTION
/* =====================================================================
   Script:      01_2026-12-03_INSERT_bdsGTE_NotaVersion1_32_0.sql
   Autor:       Equipo GTE
   Version:     1.0.0
   Descripcion: Nota de version 1.32.0.0: cuadros de texto enriquecido mas
                compactos (interlineado minimo y boton de interlineado), color
                de letra y lista con casillas; ademas los dos ajustes de
                releases que entraron despues de la 1.31.0.0.

                Va como Mejora porque es lo mas alto que se libera (el ajuste
                del combo de ambiente es un defecto y viaja dentro de la
                mejora, como marca el estandar de versionado).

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

    DECLARE @Version NVARCHAR(20) = N'1.32.0.0'
    DECLARE @Fecha   DATE         = '2026-12-03'
    DECLARE @Mejora  INT          = 2   -- tblTipoCambioVersion: 1 Proyecto, 2 Mejora, 3 Defecto
    DECLARE @Defecto INT          = 3

    DECLARE @Datos TABLE
    (
        IdTipoCambio INT           NOT NULL,
        Modulo       NVARCHAR(100) NULL,
        Descripcion  NVARCHAR(500) NOT NULL,
        Orden        INT           NOT NULL
    )

    INSERT INTO @Datos (IdTipoCambio, Modulo, Descripcion, Orden)
    VALUES
    (@Mejora, N'Cuadros de texto',
        N'Los cuadros de texto con formato (descripciones, comentarios, hallazgos, articulos, instrucciones de release) usan el interlineado minimo y ya no dejan espacio extra entre parrafos: cabe mas en pantalla y se imprimen menos hojas. Lo que se ve al capturar es lo mismo que se ve e imprime despues.', 0),
    (@Mejora, N'Cuadros de texto',
        N'Nuevo boton de interlineado en la barra del editor: Sencillo, 1.5 o Doble para los parrafos seleccionados.', 1),
    (@Mejora, N'Cuadros de texto',
        N'Nuevo boton de color de letra, con una paleta de colores que se leen bien impresos, un selector de cualquier otro color y la opcion Automatico para quitarlo.', 2),
    (@Mejora, N'Cuadros de texto',
        N'Nueva lista con casillas: convierte los renglones en casillas que se pueden marcar como hechas; Enter agrega otro renglon con casilla.', 3),
    (@Mejora, N'Releases',
        N'La lista de releases abre filtrada en Pendientes y conserva los filtros al regresar del detalle de un release.', 4),
    (@Defecto, N'Releases',
        N'Al administrar un release, el combo de ambiente del despliegue muestra todos los ambientes.', 5)

    /* ---------- Encabezado ---------- */
    INSERT INTO dbo.tblNotaVersion (Version, FechaLiberacion, Resumen, Publicada, UsuarioRegistro, Activo)
    SELECT @Version, @Fecha,
           N'Cuadros de texto mas compactos con interlineado ajustable, color de letra y lista con casillas; filtros de releases conservados.',
           0,                       -- borrador: publicar al liberar
           N'script-despliegue',
           1
    WHERE NOT EXISTS (SELECT 1 FROM dbo.tblNotaVersion n WHERE n.Version = @Version)
    PRINT 'OK: encabezado de la nota de version 1.32.0.0'

    /* ---------- Detalle ---------- */
    INSERT INTO dbo.tblNotaVersionDetalle
        (IdNotaVersion, IdTipoCambioVersion, Modulo, Descripcion, Orden, UsuarioRegistro, Activo)
    SELECT n.IdNotaVersion, d.IdTipoCambio, d.Modulo, d.Descripcion, d.Orden, N'script-despliegue', 1
    FROM @Datos d
    INNER JOIN dbo.tblNotaVersion n ON n.Version = @Version
    WHERE NOT EXISTS (SELECT 1 FROM dbo.tblNotaVersionDetalle det
                      WHERE det.IdNotaVersion = n.IdNotaVersion
                        AND det.Descripcion   = d.Descripcion)
    PRINT 'OK: detalle de la nota de version 1.32.0.0'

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
    PRINT '    UPDATE dbo.tblNotaVersion SET Publicada = 1 WHERE Version = N''1.32.0.0'''
END TRY
BEGIN CATCH
    ROLLBACK TRANSACTION
    PRINT '===== ERROR - Se hizo ROLLBACK ====='
    PRINT 'Mensaje : ' + ERROR_MESSAGE()
    PRINT 'Linea   : ' + CAST(ERROR_LINE()   AS NVARCHAR(10))
    PRINT 'Numero  : ' + CAST(ERROR_NUMBER() AS NVARCHAR(10))
END CATCH
GO

USE [bdsGTE]
GO
SET XACT_ABORT ON
GO
SET QUOTED_IDENTIFIER ON
GO
BEGIN TRANSACTION
/* =====================================================================
   Script:      03_2026-11-26_ALTER_tblProyecto_FechaCompromisoObligatoria.sql
   Autor:       Equipo GTE
   Version:     1.0.0
   Descripcion: Columna nueva tblProyecto.FechaCompromisoObligatoria (BIT,
                mismo patron que Administrado y EsMantenimiento). Se marca
                a mano desde Administracion > Proyectos. En un proyecto con
                la bandera, crear un WorkItem exige fecha compromiso desde
                el alta (el backend rechaza el alta sin ella y el formulario
                la marca obligatoria). Default 0: ningun proyecto existente
                cambia de comportamiento.
                Despues de aplicarlo hay que re-scaffoldear (ya viene
                reflejada a mano en TblProyecto.cs).
   ===================================================================== */
BEGIN TRY

    IF NOT EXISTS (
        SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS
        WHERE TABLE_SCHEMA = 'dbo' AND TABLE_NAME = 'tblProyecto'
          AND COLUMN_NAME = 'FechaCompromisoObligatoria'
    )
    BEGIN
        ALTER TABLE dbo.tblProyecto
            ADD FechaCompromisoObligatoria BIT NOT NULL
                CONSTRAINT DF_tblProyecto_FechaCompromisoObligatoria DEFAULT (0)
        PRINT 'OK: tblProyecto.FechaCompromisoObligatoria agregada -> BIT NOT NULL DEFAULT 0'
    END
    ELSE
        PRINT 'SKIP: tblProyecto.FechaCompromisoObligatoria ya existe'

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

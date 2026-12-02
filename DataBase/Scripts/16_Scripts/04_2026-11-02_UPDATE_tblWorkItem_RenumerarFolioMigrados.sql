USE [bdsGTE]
GO
SET QUOTED_IDENTIFIER ON
SET ANSI_NULLS ON
SET XACT_ABORT ON
BEGIN TRANSACTION
/* =====================================================================
   Script:      04_2026-11-02_UPDATE_tblWorkItem_RenumerarFolioMigrados.sql
   Autor:       Ana Viramontes
   Descripcion: Los work items que se migraron de un proyecto a otro
                (script 03) conservaron el folio de la serie del proyecto
                anterior (por ejemplo HELPDESK-3432 dentro de otro
                proyecto). El folio de un work item es Clave del proyecto +
                consecutivo (spGenerarFolio), asi que este script les da
                folio nuevo de la serie del proyecto donde viven ahora.
                Recibe el proyecto por Clave: EDITAR @ClaveProyecto.
   Alcance:     SOLO los items de ese proyecto cuyo folio NO empieza con
                "<Clave>-". No toca items de otros proyectos.
   Orden:       por IdWorkItem (antiguedad), para que el consecutivo nuevo
                respete el orden en que se crearon. El consecutivo sale de
                spGenerarFolio, no de MAX()+1, asi tblFolio queda
                sincronizada y el siguiente item nuevo no repite folio.
   Trazabilidad: por cada item se registra en tblBitacora (accion
                RENUMERAR_FOLIO) el folio anterior y el nuevo, y se
                imprime la lista folio anterior -> folio nuevo. GUARDALA:
                los comentarios, commits, correos y tickets que mencionen
                el folio viejo ya no lo encontraran en el sistema.
   Seguro por defecto: @Confirmar = 0 es ensayo (imprime y hace ROLLBACK).
                Para aplicar, @Confirmar = 1.
   Idempotente: una vez renumerados, ningun item cumple el filtro; correrlo
                de nuevo no cambia nada ni consume folios.
   Requiere:    03_2026-11-02_UPDATE_tblWorkItem_MigrarProyecto.sql (o
                cualquier migracion previa) y dbo.spGenerarFolio.
   ===================================================================== */
BEGIN TRY

    DECLARE @ClaveProyecto NVARCHAR(50) = N'EDITAR_PROYECTO'   -- proyecto que recibio los items
    DECLARE @Confirmar     BIT          = 0                    -- 0 = ensayo, 1 = aplicar

    DECLARE @IdProyecto INT = (SELECT IdProyecto FROM dbo.tblProyecto WHERE Clave = @ClaveProyecto)
    IF @IdProyecto IS NULL
        RAISERROR('No existe el proyecto con la Clave indicada. Edita @ClaveProyecto.', 16, 1)

    DECLARE @Pendientes TABLE (Orden INT IDENTITY(1,1), IdWorkItem INT, FolioAnterior NVARCHAR(50))
    INSERT INTO @Pendientes (IdWorkItem, FolioAnterior)
    SELECT IdWorkItem, Folio
    FROM dbo.tblWorkItem
    WHERE IdProyecto = @IdProyecto
      AND Folio NOT LIKE @ClaveProyecto + N'-%'
    ORDER BY IdWorkItem

    PRINT 'Proyecto: ' + @ClaveProyecto + ' (Id ' + CAST(@IdProyecto AS NVARCHAR(10)) + ')'
    DECLARE @TotalPendientes INT = (SELECT COUNT(*) FROM @Pendientes)
    PRINT 'Items con folio de otra serie: ' + CAST(@TotalPendientes AS NVARCHAR(10))

    DECLARE @IdWorkItem INT, @FolioAnterior NVARCHAR(50), @FolioNuevo NVARCHAR(50)
    DECLARE @Mensaje NVARCHAR(4000), @MensajeBitacora NVARCHAR(4000), @Detalle NVARCHAR(MAX), @Cambios INT = 0

    WHILE EXISTS (SELECT 1 FROM @Pendientes)
    BEGIN
        SELECT TOP (1) @IdWorkItem = IdWorkItem, @FolioAnterior = FolioAnterior FROM @Pendientes ORDER BY Orden

        EXEC dbo.spGenerarFolio
             @Serie   = @ClaveProyecto,
             @Digitos = 4,
             @Usuario = N'ScriptRenumerarFolio',
             @Folio   = @FolioNuevo OUTPUT,
             @Mensaje = @Mensaje OUTPUT

        IF @FolioNuevo IS NULL
            RAISERROR('spGenerarFolio no devolvio folio.', 16, 1)

        UPDATE dbo.tblWorkItem
           SET Folio = @FolioNuevo, UsuarioMovto = N'ScriptRenumerarFolio', FechaMovto = SYSDATETIME()
         WHERE IdWorkItem = @IdWorkItem

        SET @Detalle = N'Folio anterior: ' + @FolioAnterior + N' -> folio nuevo: ' + @FolioNuevo
        EXEC dbo.spRegistrarBitacora
             @Usuario  = N'ScriptRenumerarFolio',
             @Ip       = N'script',
             @Endpoint = N'DataBase/Scripts/16_Scripts/04',
             @Entidad  = N'WorkItem',
             @IdEntidad = @IdWorkItem,
             @Accion   = N'RENUMERAR_FOLIO',
             @Detalle  = @Detalle,
             @Mensaje  = @MensajeBitacora OUTPUT

        PRINT '  ' + @FolioAnterior + '  ->  ' + @FolioNuevo
        SET @Cambios = @Cambios + 1
        DELETE FROM @Pendientes WHERE IdWorkItem = @IdWorkItem
    END

    PRINT 'OK: folios renumerados -> ' + CAST(@Cambios AS NVARCHAR(10))

    IF @Confirmar = 1
    BEGIN
        COMMIT TRANSACTION
        PRINT '===== Script ejecutado correctamente (APLICADO) ====='
    END
    ELSE
    BEGIN
        ROLLBACK TRANSACTION
        PRINT '===== ENSAYO: no se cambio nada (ROLLBACK). Pon @Confirmar = 1 para aplicar. ====='
    END

END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION
    PRINT '===== ERROR - Se hizo ROLLBACK ====='
    PRINT 'Mensaje : ' + ERROR_MESSAGE()
    PRINT 'Linea   : ' + CAST(ERROR_LINE()   AS NVARCHAR(10))
    PRINT 'Numero  : ' + CAST(ERROR_NUMBER() AS NVARCHAR(10))
END CATCH
GO

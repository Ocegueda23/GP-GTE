USE [bdsGTE]
GO
SET QUOTED_IDENTIFIER ON
SET ANSI_NULLS ON
SET XACT_ABORT ON
BEGIN TRANSACTION
/* =====================================================================
   Script:      03_2026-11-02_UPDATE_tblWorkItem_MigrarProyecto.sql
   Autor:       Ana Viramontes
   Descripcion: Pasa todos los work items de un proyecto a otro y, si se
                pide, da de baja logica (Activo = 0) el proyecto de origen.
                Es de UNA SOLA VEZ y recibe los dos proyectos por Clave:
                EDITAR @ClaveOrigen y @ClaveDestino ANTES de correrlo.
   Seguro por defecto: @Confirmar = 0 es ensayo; imprime lo que haria,
                hace ROLLBACK y no cambia nada. Para aplicar de verdad,
                @Confirmar = 1.
   Que se mueve:   tblWorkItem.IdProyecto (todos los items del origen,
                   activos o no). El trigger trWorkItemHistorialCampo deja
                   el cambio en el historial de campos del item.
   Folios:         con @Renumerar = 1 (por defecto) los items migrados reciben
                   folio nuevo de la serie del destino (Clave-####, via
                   spGenerarFolio, en orden de antiguedad) y el folio anterior
                   queda en tblBitacora (RENUMERAR_FOLIO) y en la lista que se
                   imprime: GUARDALA, el folio viejo deja de existir. Con
                   @Renumerar = 0 conservan su folio (usar el script 04 si
                   despues se quiere renumerar).
   Que NO se mueve: releases, solicitudes, incidentes, riesgos, hitos,
                   presupuesto, casos de prueba, reglas de negocio,
                   repositorios, ambientes, cadena de aprobacion ni roles
                   por proyecto. El script los CUENTA; si quedan, la baja
                   del proyecto se omite (el proyecto sigue activo) para
                   no dejarlos colgando de un proyecto dado de baja.
   Efecto en costos: el tiempo registrado (tblRegistroTiempo) cuelga del
                   item, asi que TODO el costo historico de esos items
                   pasa al proyecto destino en R08, R09 y la consulta de
                   costo del portafolio. Si el proyecto origen tenia
                   presupuesto, no se traslada.
   Idempotente: si el origen ya no tiene items, no cambia nada; la baja
                solo se aplica si el proyecto sigue activo.
   Requiere:    que existan y esten activos ambos proyectos.
   ===================================================================== */
BEGIN TRY

    DECLARE @ClaveOrigen  NVARCHAR(50) = N'HSISM'    -- proyecto que se quiere eliminar
    DECLARE @ClaveDestino NVARCHAR(50) = N'SINDET'   -- proyecto que recibe los items
    DECLARE @Confirmar    BIT          = 1                   -- 0 = ensayo, 1 = aplicar
    DECLARE @DarDeBaja    BIT          = 1                   -- baja logica del origen si queda sin dependencias
    DECLARE @Renumerar    BIT          = 1                   -- 1 = los items migrados toman folio de la serie del destino

    DECLARE @IdOrigen INT, @IdDestino INT, @NombreOrigen NVARCHAR(200), @NombreDestino NVARCHAR(200)

    SELECT @IdOrigen = IdProyecto, @NombreOrigen = Nombre FROM dbo.tblProyecto WHERE Clave = @ClaveOrigen
    SELECT @IdDestino = IdProyecto, @NombreDestino = Nombre FROM dbo.tblProyecto WHERE Clave = @ClaveDestino AND Activo = 1

    IF @IdOrigen IS NULL
        RAISERROR('No existe el proyecto origen con Clave indicada. Edita @ClaveOrigen.', 16, 1)
    IF @IdDestino IS NULL
        RAISERROR('No existe un proyecto destino ACTIVO con Clave indicada. Edita @ClaveDestino.', 16, 1)
    IF @IdOrigen = @IdDestino
        RAISERROR('El proyecto origen y el destino son el mismo.', 16, 1)

    PRINT 'Origen : ' + @ClaveOrigen + ' - ' + @NombreOrigen + ' (Id ' + CAST(@IdOrigen AS NVARCHAR(10)) + ')'
    PRINT 'Destino: ' + @ClaveDestino + ' - ' + @NombreDestino + ' (Id ' + CAST(@IdDestino AS NVARCHAR(10)) + ')'

    /* ---------- Items a mover ---------- */
    DECLARE @Items INT = (SELECT COUNT(*) FROM dbo.tblWorkItem WHERE IdProyecto = @IdOrigen)
    DECLARE @ItemsActivos INT = (SELECT COUNT(*) FROM dbo.tblWorkItem WHERE IdProyecto = @IdOrigen AND Activo = 1)
    DECLARE @MinutosRegistrados INT = (
        SELECT ISNULL(SUM(rt.Minutos), 0)
        FROM dbo.tblRegistroTiempo rt
        INNER JOIN dbo.tblWorkItem w ON w.IdWorkItem = rt.IdWorkItem
        WHERE w.IdProyecto = @IdOrigen AND rt.Activo = 1)
    PRINT 'Work items a migrar: ' + CAST(@Items AS NVARCHAR(10)) + ' (activos: ' + CAST(@ItemsActivos AS NVARCHAR(10))
        + '), con ' + CAST(@MinutosRegistrados / 60 AS NVARCHAR(10)) + ' h registradas cuyo costo cambia de proyecto'

    /* Items de OTROS proyectos que cuelgan de un padre del origen: quedarian con padre en otro proyecto. */
    DECLARE @HijosAjenos INT = (
        SELECT COUNT(*) FROM dbo.tblWorkItem h
        INNER JOIN dbo.tblWorkItem p ON p.IdWorkItem = h.IdPadre
        WHERE p.IdProyecto = @IdOrigen AND h.IdProyecto <> @IdOrigen)
    IF @HijosAjenos > 0
        PRINT 'AVISO: ' + CAST(@HijosAjenos AS NVARCHAR(10)) + ' item(s) de otros proyectos tienen como padre un item del origen.'

    /* Items del origen incluidos en releases: el release se queda en el origen, el item ya no. */
    DECLARE @ItemsEnRelease INT = (
        SELECT COUNT(*) FROM dbo.tblWorkItem WHERE IdProyecto = @IdOrigen AND IdRelease IS NOT NULL)
    IF @ItemsEnRelease > 0
        PRINT 'AVISO: ' + CAST(@ItemsEnRelease AS NVARCHAR(10)) + ' item(s) estan en un release; el release no se mueve.'

    /* Items que se van a mover, en orden de antiguedad, para renumerar despues. */
    DECLARE @Migrados TABLE (Orden INT IDENTITY(1,1), IdWorkItem INT, FolioAnterior NVARCHAR(50))
    INSERT INTO @Migrados (IdWorkItem, FolioAnterior)
    SELECT IdWorkItem, Folio FROM dbo.tblWorkItem WHERE IdProyecto = @IdOrigen ORDER BY IdWorkItem

    UPDATE dbo.tblWorkItem
       SET IdProyecto   = @IdDestino,
           UsuarioMovto = N'ScriptMigrarProyecto',
           FechaMovto   = SYSDATETIME()
     WHERE IdProyecto = @IdOrigen
    PRINT 'OK: work items migrados -> ' + CAST(@@ROWCOUNT AS NVARCHAR(10))

    /* ---------- Renumeracion de folios a la serie del destino ---------- */
    IF @Renumerar = 1
    BEGIN
        DECLARE @IdWi INT, @FolioAnt NVARCHAR(50), @FolioNuevo NVARCHAR(50)
        DECLARE @MsgFolio NVARCHAR(4000), @MsgBitacora NVARCHAR(4000), @DetalleFolio NVARCHAR(MAX), @Renumerados INT = 0

        PRINT 'Folios (anterior -> nuevo). GUARDA esta lista:'
        WHILE EXISTS (SELECT 1 FROM @Migrados)
        BEGIN
            SELECT TOP (1) @IdWi = IdWorkItem, @FolioAnt = FolioAnterior FROM @Migrados ORDER BY Orden

            EXEC dbo.spGenerarFolio
                 @Serie   = @ClaveDestino,
                 @Digitos = 4,
                 @Usuario = N'ScriptMigrarProyecto',
                 @Folio   = @FolioNuevo OUTPUT,
                 @Mensaje = @MsgFolio OUTPUT

            IF @FolioNuevo IS NULL
                RAISERROR('spGenerarFolio no devolvio folio.', 16, 1)

            UPDATE dbo.tblWorkItem SET Folio = @FolioNuevo WHERE IdWorkItem = @IdWi

            SET @DetalleFolio = N'Folio anterior: ' + @FolioAnt + N' -> folio nuevo: ' + @FolioNuevo
            EXEC dbo.spRegistrarBitacora
                 @Usuario   = N'ScriptMigrarProyecto',
                 @Ip        = N'script',
                 @Endpoint  = N'DataBase/Scripts/16_Scripts/03',
                 @Entidad   = N'WorkItem',
                 @IdEntidad = @IdWi,
                 @Accion    = N'RENUMERAR_FOLIO',
                 @Detalle   = @DetalleFolio,
                 @Mensaje   = @MsgBitacora OUTPUT

            PRINT '  ' + @FolioAnt + '  ->  ' + @FolioNuevo
            SET @Renumerados = @Renumerados + 1
            DELETE FROM @Migrados WHERE IdWorkItem = @IdWi
        END
        PRINT 'OK: folios renumerados -> ' + CAST(@Renumerados AS NVARCHAR(10))
    END

    /* ---------- Dependencias que quedan en el origen ---------- */
    DECLARE @Dependencias TABLE (Tabla NVARCHAR(60), Registros INT)
    INSERT INTO @Dependencias (Tabla, Registros)
    SELECT Tabla, Registros FROM (
        SELECT N'tblRelease' AS Tabla, COUNT(*) AS Registros FROM dbo.tblRelease WHERE IdProyecto = @IdOrigen AND Activo = 1
        UNION ALL SELECT N'tblSolicitud', COUNT(*) FROM dbo.tblSolicitud WHERE IdProyecto = @IdOrigen
        UNION ALL SELECT N'tblIncidente', COUNT(*) FROM dbo.tblIncidente WHERE IdProyecto = @IdOrigen
        UNION ALL SELECT N'tblRiesgo', COUNT(*) FROM dbo.tblRiesgo WHERE IdProyecto = @IdOrigen AND Activo = 1
        UNION ALL SELECT N'tblHito', COUNT(*) FROM dbo.tblHito WHERE IdProyecto = @IdOrigen
        UNION ALL SELECT N'tblPresupuestoProyecto', COUNT(*) FROM dbo.tblPresupuestoProyecto WHERE IdProyecto = @IdOrigen AND Activo = 1
        UNION ALL SELECT N'tblCasoPrueba', COUNT(*) FROM dbo.tblCasoPrueba WHERE IdProyecto = @IdOrigen
        UNION ALL SELECT N'tblReglaNegocio', COUNT(*) FROM dbo.tblReglaNegocio WHERE IdProyecto = @IdOrigen
        UNION ALL SELECT N'tblRepositorio', COUNT(*) FROM dbo.tblRepositorio WHERE IdProyecto = @IdOrigen
        UNION ALL SELECT N'tblAmbiente', COUNT(*) FROM dbo.tblAmbiente WHERE IdProyecto = @IdOrigen
        UNION ALL SELECT N'tblObjetivoOkr', COUNT(*) FROM dbo.tblObjetivoOkr WHERE IdProyecto = @IdOrigen
        UNION ALL SELECT N'tblCadenaAprobacionProyecto', COUNT(*) FROM dbo.tblCadenaAprobacionProyecto WHERE IdProyecto = @IdOrigen
        UNION ALL SELECT N'tblUsuarioRol', COUNT(*) FROM dbo.tblUsuarioRol WHERE IdProyecto = @IdOrigen
        UNION ALL SELECT N'tblAmbitoRegla', COUNT(*) FROM dbo.tblAmbitoRegla WHERE IdProyecto = @IdOrigen
        UNION ALL SELECT N'tblReglaNegocioImpacto', COUNT(*) FROM dbo.tblReglaNegocioImpacto WHERE IdProyectoAfectado = @IdOrigen
    ) d WHERE Registros > 0

    DECLARE @Pendientes INT = (SELECT COUNT(*) FROM @Dependencias)
    IF @Pendientes > 0
    BEGIN
        PRINT 'Dependencias que SIGUEN en el origen (no se movieron):'
        DECLARE @Linea NVARCHAR(200)
        DECLARE cur CURSOR LOCAL FAST_FORWARD FOR SELECT Tabla + N': ' + CAST(Registros AS NVARCHAR(10)) FROM @Dependencias
        OPEN cur
        FETCH NEXT FROM cur INTO @Linea
        WHILE @@FETCH_STATUS = 0
        BEGIN
            PRINT '  - ' + @Linea
            FETCH NEXT FROM cur INTO @Linea
        END
        CLOSE cur
        DEALLOCATE cur
    END

    /* ---------- Baja logica del origen ---------- */
    IF @DarDeBaja = 1
    BEGIN
        IF @Pendientes > 0
            PRINT 'SKIP: el proyecto origen NO se da de baja porque aun tiene dependencias (ver lista).'
        ELSE
        BEGIN
            UPDATE dbo.tblProyecto
               SET Activo = 0, UsuarioMovto = N'ScriptMigrarProyecto', FechaMovto = SYSDATETIME()
             WHERE IdProyecto = @IdOrigen AND Activo = 1
            PRINT 'OK: proyecto origen dado de baja -> ' + CAST(@@ROWCOUNT AS NVARCHAR(10))
        END
    END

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

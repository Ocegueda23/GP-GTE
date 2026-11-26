USE [bdsGTE]
GO
/* =====================================================================
   Script:      01_2026-11-25_UPDATE_tblFolio_SeriesSinAnio.sql
   Version:     1.0.0
   Autor:       Equipo GTE
   Descripcion: Las series SOL, TKT, INC y PRY dejan de llevar el anio
                (SOL-2026 -> SOL). Siembra la serie nueva con el mayor
                consecutivo ya usado en las series con anio, para que el
                numero no reinicie en 0001. Idempotente: solo sube, nunca baja.
   ===================================================================== */
SET NOCOUNT ON;
BEGIN TRANSACTION
BEGIN TRY
    DECLARE @Prefijos TABLE (Prefijo NVARCHAR(10) PRIMARY KEY);
    INSERT INTO @Prefijos (Prefijo) VALUES (N'SOL'), (N'TKT'), (N'INC'), (N'PRY');

    DECLARE @Maximos TABLE (Prefijo NVARCHAR(50) PRIMARY KEY, Maximo INT NOT NULL);
    INSERT INTO @Maximos (Prefijo, Maximo)
    SELECT p.Prefijo, ISNULL(MAX(f.UltimoConsecutivo), 0)
      FROM @Prefijos p
      LEFT JOIN dbo.tblFolio f
        ON f.Serie LIKE p.Prefijo + N'-[0-9][0-9][0-9][0-9]'
     GROUP BY p.Prefijo;

    -- Releases: REL-<clave>-<anio> -> REL-<clave>
    INSERT INTO @Maximos (Prefijo, Maximo)
    SELECT LEFT(f.Serie, LEN(f.Serie) - 5), MAX(f.UltimoConsecutivo)
      FROM dbo.tblFolio f
     WHERE f.Serie LIKE N'REL-%-[0-9][0-9][0-9][0-9]'
     GROUP BY LEFT(f.Serie, LEN(f.Serie) - 5);

    INSERT INTO dbo.tblFolio (Serie, UltimoConsecutivo)
    SELECT m.Prefijo, m.Maximo
      FROM @Maximos m
     WHERE NOT EXISTS (SELECT 1 FROM dbo.tblFolio f WHERE f.Serie = m.Prefijo);

    UPDATE f
       SET f.UltimoConsecutivo = m.Maximo
      FROM dbo.tblFolio f
      JOIN @Maximos m ON m.Prefijo = f.Serie
     WHERE f.UltimoConsecutivo < m.Maximo;

    COMMIT TRANSACTION;
    PRINT 'OK: series de folio sin anio sembradas';
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    DECLARE @Msg NVARCHAR(4000) = ERROR_MESSAGE();
    RAISERROR(@Msg, 16, 1);
END CATCH

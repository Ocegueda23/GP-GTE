USE [bdsGTE]
GO
SET XACT_ABORT ON
BEGIN TRANSACTION
/* =====================================================================
   Script:      01_2026-11-02_INSERT_tblTarifaNivel_TarifasReales.sql
   Autor:       Ana Viramontes
   Descripcion: Tarifas por nivel acordes al mercado mexicano. Las tarifas
                sembradas (Junior 75, Master 100, Senior 125, vigentes desde
                2020-01-01) eran simbolicas y subestimaban el costo de
                releases y proyectos (R08, R09, R18).
                Base: sueldo bruto mensual medio de desarrollador (Junior
                26,000 / Master 44,000 / Senior 78,000) x 1.4 de carga
                (IMSS, aguinaldo, vacaciones, prestaciones) / 160 h.
                Se AGREGA una tarifa nueva vigente desde 2026-01-01 y NO se
                toca la anterior: los registros de tiempo previos a esa
                fecha conservan su costo y los posteriores usan la nueva
                (dbo.vwCostoRegistroTiempo toma la de mayor VigenciaDesde).
   Idempotente: solo inserta si ya no existe tarifa del nivel con esa
                VigenciaDesde (UQ_tblTarifaNivel_NivelVigencia).
   Requiere:    tblNivel con Junior, Master y Senior.
   ===================================================================== */
BEGIN TRY

    DECLARE @Vigencia DATE = '2026-01-01'

    INSERT INTO dbo.tblTarifaNivel (IdNivel, CostoHora, VigenciaDesde, UsuarioRegistro, Activo)
    SELECT n.IdNivel, v.CostoHora, @Vigencia, N'ScriptTarifasReales', 1
    FROM (VALUES (N'Junior', 225.00), (N'Master', 385.00), (N'Senior', 680.00)) v(Nombre, CostoHora)
    INNER JOIN dbo.tblNivel n ON n.Nombre = v.Nombre
    WHERE NOT EXISTS (SELECT 1 FROM dbo.tblTarifaNivel t
                      WHERE t.IdNivel = n.IdNivel AND t.VigenciaDesde = @Vigencia)

    PRINT 'OK: tarifas nuevas insertadas -> ' + CAST(@@ROWCOUNT AS NVARCHAR(10))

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

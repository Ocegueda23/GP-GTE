USE [bdsGTE]
GO
SET XACT_ABORT ON
BEGIN TRANSACTION
/* =====================================================================
   Script:      02_2026-11-02_INSERT_tblNivel_Arquitecto.sql
   Autor:       Ana Viramontes
   Descripcion: Agrega el nivel Arquitecto, el mas alto de la jerarquia
                Junior < Master < Senior < Arquitecto.
                1) Ajusta tblNivel.Orden a esa jerarquia (la semilla tenia
                   Senior=2 y Master=3) y da de alta Arquitecto con Orden 4.
                2) Tarifa de Arquitecto: $920/h vigente desde 2026-01-01
                   (sueldo medio 105,000 x 1.4 de carga / 160 h; mismo
                   criterio del script 01).
                3) Matriz de presupuesto: copia los renglones del nivel
                   Senior para que los work items asignados a un Arquitecto
                   tengan presupuesto automatico; afinarlos despues.
   Idempotente: el nivel, la tarifa y cada renglon de la matriz solo se
                insertan si no existen; el Orden se fija por nombre.
   Requiere:    01_2026-11-02_INSERT_tblTarifaNivel_TarifasReales.sql.
   ===================================================================== */
BEGIN TRY

    UPDATE dbo.tblNivel
       SET Orden = v.Orden, UsuarioMovto = N'ScriptNivelArquitecto', FechaMovto = SYSDATETIME()
      FROM dbo.tblNivel n
     INNER JOIN (VALUES (N'Junior', 1), (N'Master', 2), (N'Senior', 3)) v(Nombre, Orden)
        ON v.Nombre = n.Nombre
     WHERE n.Orden <> v.Orden
    PRINT 'OK: Orden de niveles ajustado -> ' + CAST(@@ROWCOUNT AS NVARCHAR(10))

    INSERT INTO dbo.tblNivel (Nombre, Orden, UsuarioRegistro, Activo)
    SELECT N'Arquitecto', 4, N'ScriptNivelArquitecto', 1
    WHERE NOT EXISTS (SELECT 1 FROM dbo.tblNivel WHERE Nombre = N'Arquitecto')
    PRINT 'OK: nivel Arquitecto insertado -> ' + CAST(@@ROWCOUNT AS NVARCHAR(10))

    DECLARE @IdArquitecto INT = (SELECT IdNivel FROM dbo.tblNivel WHERE Nombre = N'Arquitecto')
    DECLARE @IdSenior     INT = (SELECT IdNivel FROM dbo.tblNivel WHERE Nombre = N'Senior')

    INSERT INTO dbo.tblTarifaNivel (IdNivel, CostoHora, VigenciaDesde, UsuarioRegistro, Activo)
    SELECT @IdArquitecto, 920.00, '2026-01-01', N'ScriptNivelArquitecto', 1
    WHERE NOT EXISTS (SELECT 1 FROM dbo.tblTarifaNivel
                      WHERE IdNivel = @IdArquitecto AND VigenciaDesde = '2026-01-01')
    PRINT 'OK: tarifa de Arquitecto insertada -> ' + CAST(@@ROWCOUNT AS NVARCHAR(10))

    INSERT INTO dbo.tblMatrizPresupuesto (IdComplejidad, IdNivel, Minutos, Puntos, UsuarioRegistro, Activo)
    SELECT m.IdComplejidad, @IdArquitecto, m.Minutos, m.Puntos, N'ScriptNivelArquitecto', 1
    FROM dbo.tblMatrizPresupuesto m
    WHERE m.IdNivel = @IdSenior AND m.Activo = 1
      AND NOT EXISTS (SELECT 1 FROM dbo.tblMatrizPresupuesto x
                      WHERE x.IdComplejidad = m.IdComplejidad AND x.IdNivel = @IdArquitecto)
    PRINT 'OK: renglones de matriz copiados -> ' + CAST(@@ROWCOUNT AS NVARCHAR(10))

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

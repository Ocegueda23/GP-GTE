using GTE.Domain.Reportes;

namespace GTE.Domain.Tests;

public class SemaforoProyectoTests
{
    private static readonly DateOnly Hoy = new(2026, 11, 25);

    private static DatosSemaforoProyecto Datos(
        bool mantenimiento = false, DateOnly? inicio = null, DateOnly? fin = null, int total = 10,
        int terminados = 5, int presupuesto = 0, int registrados = 0, int bugs = 0, int riesgos = 0,
        int materializados = 0, DateOnly? ultima = null)
        => new(mantenimiento,
            inicio ?? new DateOnly(2026, 11, 1), fin ?? new DateOnly(2026, 12, 1), total, terminados,
            presupuesto, registrados, bugs, riesgos, materializados, ultima ?? Hoy.AddDays(-1), Hoy);

    [Fact]
    public void ProyectoEnTiempoSinAlertasEsVerde()
    {
        var r = SemaforoProyecto.Calcular(Datos(terminados: 8));
        Assert.Equal(ColorSemaforo.Verde, r.Color);
        Assert.Empty(r.Motivos);
    }

    [Fact]
    public void PasadaLaFechaFinSinTerminarEsRojo()
    {
        var r = SemaforoProyecto.Calcular(Datos(fin: Hoy.AddDays(-3)));
        Assert.Equal(ColorSemaforo.Rojo, r.Color);
        Assert.Contains(r.Motivos, m => m.Contains("3 dia"));
    }

    [Fact]
    public void ElAvanceMuyPorDebajoDelCalendarioEsAmbar()
    {
        // 24 de 30 dias transcurridos (80%) con 40% de avance.
        var r = SemaforoProyecto.Calcular(Datos(inicio: Hoy.AddDays(-24), fin: Hoy.AddDays(6), terminados: 4));
        Assert.Equal(ColorSemaforo.Ambar, r.Color);
    }

    [Fact]
    public void RiesgoMaterializadoOSobrecostoSonRojo()
    {
        Assert.Equal(ColorSemaforo.Rojo, SemaforoProyecto.Calcular(Datos(terminados: 8, materializados: 1)).Color);
        Assert.Equal(ColorSemaforo.Rojo,
            SemaforoProyecto.Calcular(Datos(terminados: 8, presupuesto: 600, registrados: 800)).Color);
        Assert.Equal(ColorSemaforo.Verde,
            SemaforoProyecto.Calcular(Datos(terminados: 8, presupuesto: 600, registrados: 700)).Color);
    }

    [Fact]
    public void BugsRiesgosYFaltaDeActividadSonAmbar()
    {
        Assert.Equal(ColorSemaforo.Ambar, SemaforoProyecto.Calcular(Datos(terminados: 8, bugs: 5)).Color);
        Assert.Equal(ColorSemaforo.Ambar, SemaforoProyecto.Calcular(Datos(terminados: 8, riesgos: 1)).Color);
        Assert.Equal(ColorSemaforo.Ambar,
            SemaforoProyecto.Calcular(Datos(terminados: 8, ultima: Hoy.AddDays(-20))).Color);
    }

    [Fact]
    public void SinFechasPlanQuedaGrisSalvoQueOtraReglaYaLoCalifique()
    {
        var sinFechas = new DatosSemaforoProyecto(false, null, null, 10, 5, 0, 0, 0, 0, 0, Hoy, Hoy);
        Assert.Equal(ColorSemaforo.Gris, SemaforoProyecto.Calcular(sinFechas).Color);
        Assert.Equal(ColorSemaforo.Ambar, SemaforoProyecto.Calcular(sinFechas with { RiesgosAbiertos = 1 }).Color);
    }

    [Fact]
    public void MantenimientoNoSeCalificaPorPlazo()
    {
        var r = SemaforoProyecto.Calcular(Datos(mantenimiento: true, fin: Hoy.AddDays(-30)));
        Assert.Equal(ColorSemaforo.Verde, r.Color);
    }
}

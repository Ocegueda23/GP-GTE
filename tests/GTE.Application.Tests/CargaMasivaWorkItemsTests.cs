using GTE.Application.Interfaces;
using GTE.Application.WorkItems.CargaMasiva;
using GTE.Domain.WorkItems;
using Xunit;

namespace GTE.Application.Tests;

public class CargaMasivaWorkItemsTests
{
    // Miercoles: con hoy fijo los rangos de fechas de las pruebas son deterministas.
    private static readonly DateOnly Hoy = new(2026, 11, 4);

    private static ContextoValidacionCarga Contexto(
        IEnumerable<int>? enProceso = null, IEnumerable<ExistenteCarga>? existentes = null)
    {
        var catalogos = new CatalogosCarga(
            [new ProyectoCarga(1, "PROY01", "Proyecto uno")],
            [new ElementoCatalogoCarga(4, "Tarea")],
            [new ElementoCatalogoCarga(2, "Media")],
            [new ElementoCatalogoCarga(10, "Baja"), new ElementoCatalogoCarga(11, "Alta")],
            [
                new UsuarioCarga(7, "Maria Lopez", "maria@x.com", 3),
                new UsuarioCarga(8, "Juan Perez", "juan1@x.com", null),
                new UsuarioCarga(9, "Juan Perez", "juan2@x.com", null),
            ]);
        return new ContextoValidacionCarga(
            catalogos,
            new Dictionary<(int, int), PresupuestoMatriz> { [(10, 3)] = new PresupuestoMatriz(480, 3m) },
            (enProceso ?? []).ToHashSet(),
            (existentes ?? []).ToList());
    }

    private static FilaCargaCruda Fila(
        int numero = 2, string? proyecto = "PROY01", string? tipo = "Tarea", string? titulo = "Ajuste",
        string? prioridad = "Media", string? asignado = "Maria Lopez", string? estatus = "Terminado",
        string? inicio = "2026-11-02", string? fin = "2026-11-04", decimal? horas = 8, string? complejidad = null)
        => new(numero, proyecto, tipo, titulo, null, prioridad, complejidad, asignado, estatus,
            inicio is null ? null : DateTime.Parse(inicio), inicio,
            fin is null ? null : DateTime.Parse(fin), fin, horas, horas?.ToString());

    private static FilaCargaValidada Validar(FilaCargaCruda fila, ContextoValidacionCarga? contexto = null)
        => ValidadorCargaMasiva.Validar([fila], contexto ?? Contexto(), Hoy)[0];

    [Fact]
    public void FilaCompletaGeneraPlanConPresupuestoDeLaMatriz()
    {
        var resultado = Validar(Fila());

        Assert.True(resultado.EsValida);
        var plan = resultado.Plan!;
        Assert.Equal(EstatusWorkItem.Terminado, plan.IdEstatusFinal);
        Assert.Equal(10, plan.IdComplejidad);    // la de menor Orden, como el alta manual
        Assert.Equal(480, plan.MinutosPresupuesto);
        Assert.Equal(3m, plan.PuntosHistoria);
        Assert.Equal(new DateTime(2026, 11, 2), plan.FechaInicio);
    }

    [Fact]
    public void LasHorasSeRepartenPorDiaHabilYLaSumaEsExacta()
    {
        // 2026-11-02 lunes a 2026-11-04 miercoles, 8 h = 480 min: 160 por dia
        var plan = Validar(Fila()).Plan!;
        Assert.Equal(3, plan.Tiempos.Count);
        Assert.All(plan.Tiempos, t => Assert.Equal(160, t.Minutos));

        // 10 min entre 3 dias: 4 + 3 + 3
        var residuo = Validar(Fila(horas: 10m / 60m)).Plan;
        // 10/60 h redondea a 10 min
        Assert.Equal(10, residuo!.Tiempos.Sum(t => t.Minutos));
        Assert.Equal([4, 3, 3], residuo.Tiempos.Select(t => t.Minutos));
    }

    [Fact]
    public void ElFinDeSemanaNoRecibeHorasSiHayDiasHabiles()
    {
        // sabado 31/oct a martes 03/nov
        var plan = Validar(Fila(inicio: "2026-10-31", fin: "2026-11-03", horas: 4)).Plan!;
        Assert.DoesNotContain(plan.Tiempos, t => t.Fecha.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday);
        Assert.Equal(240, plan.Tiempos.Sum(t => t.Minutos));
    }

    [Fact]
    public void MasDe24HorasPorDiaNoCabe()
    {
        var resultado = Validar(Fila(inicio: "2026-11-04", fin: "2026-11-04", horas: 30));
        Assert.False(resultado.EsValida);
        Assert.Contains(resultado.Errores, e => e.Contains("24 h por dia"));
    }

    [Fact]
    public void TerminadoExigeFechaFinYPendienteLaPideVacia()
    {
        Assert.Contains(Validar(Fila(fin: null)).Errores, e => e.StartsWith("Fecha fin"));
        Assert.Contains(Validar(Fila(estatus: "Pendiente")).Errores, e => e.Contains("debe ir vacia"));
        Assert.True(Validar(Fila(estatus: "pendiente", fin: null)).EsValida);
    }

    [Fact]
    public void LasFechasFuturasYInvertidasSeRechazan()
    {
        Assert.Contains(Validar(Fila(fin: "2026-11-05")).Errores, e => e.Contains("futuro"));
        Assert.Contains(Validar(Fila(inicio: "2026-11-04", fin: "2026-11-02")).Errores, e => e.Contains("anterior"));
    }

    [Fact]
    public void ElEstatusSoloAdmitePendienteOTerminado()
    {
        Assert.Contains(Validar(Fila(estatus: "En Proceso")).Errores, e => e.StartsWith("Estatus"));
    }

    [Fact]
    public void ElCatalogoSeComparaSinAcentosNiMayusculas()
    {
        Assert.True(Validar(Fila(proyecto: "proy01", asignado: "MARIA LOPEZ", tipo: " tarea ")).EsValida);
        Assert.True(Validar(Fila(proyecto: "PROY01 - Proyecto uno")).EsValida);
    }

    [Fact]
    public void UnValorFueraDelCatalogoSeReportaPorColumna()
    {
        var errores = Validar(Fila(proyecto: "NOEXISTE", tipo: "Otro", prioridad: "Rara", asignado: "Nadie")).Errores;
        Assert.Equal(4, errores.Count);
    }

    [Fact]
    public void UnNombreHomonimoPideElegirLaOpcionConCorreo()
    {
        var ambiguo = Validar(Fila(asignado: "Juan Perez"));
        Assert.Contains(ambiguo.Errores, e => e.Contains("mas de una persona"));

        Assert.True(Validar(Fila(asignado: "Juan Perez (juan2@x.com)")).EsValida);
    }

    [Fact]
    public void NoSeDuplicaContraLoExistenteNiDentroDelArchivo()
    {
        var existente = new ExistenteCarga(1, "ajuste", 7, new DateOnly(2026, 11, 2));
        Assert.Contains(Validar(Fila(), Contexto(existentes: [existente])).Errores, e => e.Contains("Ya existe"));

        var filas = ValidadorCargaMasiva.Validar([Fila(2), Fila(3, titulo: "  AJUSTE ")], Contexto(), Hoy);
        Assert.True(filas[0].EsValida);
        Assert.Contains(filas[1].Errores, e => e.Contains("fila 2"));
    }

    [Fact]
    public void LaDescripcionNuncaSeInterpretaComoHtml()
    {
        var fila = Fila() with { Descripcion = "<script>alert(1)</script>\nsegunda linea" };
        var plan = Validar(fila).Plan!;
        Assert.DoesNotContain("<script>", plan.DescripcionHtml);
        Assert.Contains("&lt;script&gt;", plan.DescripcionHtml);
        Assert.Contains("<p>segunda linea</p>", plan.DescripcionHtml);
    }

    [Fact]
    public void ElTituloQuedaEnUnaLineaYTieneTope()
    {
        Assert.Equal("uno dos", Validar(Fila(titulo: "uno\r\n dos")).Plan!.Titulo);
        Assert.Contains(Validar(Fila(titulo: new string('x', 201))).Errores, e => e.StartsWith("Titulo"));
    }

    [Fact]
    public void LaDescripcionDelAvanceVaAlRegistroDeTiempoYSinEllaQuedaElTextoPorDefecto()
    {
        var conAvance = Validar(Fila() with { DescripcionAvance = "  Se ajustaron\r\nlos filtros  " }).Plan!;
        Assert.Equal("Se ajustaron los filtros", conAvance.DescripcionAvance);

        Assert.Equal("Carga masiva", Validar(Fila()).Plan!.DescripcionAvance);
    }

    [Fact]
    public void LaDescripcionDelAvanceTieneTope()
    {
        var errores = Validar(Fila() with { DescripcionAvance = new string('x', 501) }).Errores;
        Assert.Contains(errores, e => e.StartsWith("Descripcion avance"));
        Assert.True(Validar(Fila() with { DescripcionAvance = new string('x', 500) }).EsValida);
    }

    [Fact]
    public void FaltantesObligatoriosSeReportanTodosJuntos()
    {
        var errores = Validar(new FilaCargaCruda(2, null, null, null, null, null, null, null, null, null, null, null, null, null, null)).Errores;
        Assert.True(errores.Count >= 8);
    }
}

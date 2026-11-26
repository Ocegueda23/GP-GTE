namespace GTE.Domain.Reportes;

public enum ColorSemaforo
{
    Verde = 1,
    Ambar = 2,
    Rojo = 3,
    /// <summary>No se puede calificar: faltan las fechas plan.</summary>
    Gris = 4,
}

/// <summary>Datos de un proyecto con los que se califica su semaforo (R19).</summary>
public record DatosSemaforoProyecto(
    bool EsMantenimiento,
    DateOnly? FechaInicioPlan,
    DateOnly? FechaFinPlan,
    int WorkItemsTotales,
    int WorkItemsTerminados,
    int MinutosPresupuesto,
    int MinutosRegistrados,
    int BugsAbiertos,
    int RiesgosAbiertos,
    int RiesgosMaterializados,
    DateOnly? UltimaActividad,
    DateOnly Hoy);

public record ResultadoSemaforo(ColorSemaforo Color, IReadOnlyList<string> Motivos);

/// <summary>
/// Regla unica del semaforo de R19, sin base de datos para poder probarla. Rojo gana sobre ambar
/// y ambar sobre verde; cada regla que se cumple deja su motivo escrito. Un proyecto de
/// mantenimiento no tiene fecha fin ni avance contra calendario: solo se le aplican las reglas
/// de actividad, bugs y riesgos.
/// </summary>
public static class SemaforoProyecto
{
    public const int UmbralAvanceAmbarPuntos = 15;
    public const int UmbralSobrecostoRojoPorcentaje = 20;
    public const int DiasSinActividadAmbar = 14;
    public const int BugsAbiertosAmbar = 5;

    public static ResultadoSemaforo Calcular(DatosSemaforoProyecto d)
    {
        var rojos = new List<string>();
        var ambares = new List<string>();
        var sinFechasPlan = false;

        if (!d.EsMantenimiento)
        {
            if (d.FechaInicioPlan is null || d.FechaFinPlan is null)
            {
                sinFechasPlan = true;
            }
            else
            {
                var inicio = d.FechaInicioPlan.Value;
                var fin = d.FechaFinPlan.Value;
                var terminado = d.WorkItemsTotales > 0 && d.WorkItemsTerminados == d.WorkItemsTotales;

                if (d.Hoy > fin && !terminado)
                {
                    rojos.Add($"Atrasado {d.Hoy.DayNumber - fin.DayNumber} dia(s) sobre la fecha fin plan");
                }
                else if (d.WorkItemsTotales > 0 && fin > inicio)
                {
                    var duracion = fin.DayNumber - inicio.DayNumber;
                    var transcurrido = Math.Clamp(d.Hoy.DayNumber - inicio.DayNumber, 0, duracion);
                    var calendario = transcurrido * 100.0 / duracion;
                    var avance = d.WorkItemsTerminados * 100.0 / d.WorkItemsTotales;
                    if (calendario - avance > UmbralAvanceAmbarPuntos)
                    {
                        ambares.Add($"Avance {avance:0}% contra {calendario:0}% del calendario");
                    }
                }
            }
        }

        if (d.RiesgosMaterializados > 0)
        {
            rojos.Add($"{d.RiesgosMaterializados} riesgo(s) materializado(s)");
        }
        else if (d.RiesgosAbiertos > 0)
        {
            ambares.Add($"{d.RiesgosAbiertos} riesgo(s) abierto(s)");
        }

        if (d.MinutosPresupuesto > 0)
        {
            var exceso = (d.MinutosRegistrados - d.MinutosPresupuesto) * 100.0 / d.MinutosPresupuesto;
            if (exceso > UmbralSobrecostoRojoPorcentaje)
            {
                rojos.Add($"Horas {exceso:0}% por encima del presupuesto");
            }
        }

        if (d.BugsAbiertos >= BugsAbiertosAmbar)
        {
            ambares.Add($"{d.BugsAbiertos} bugs o correcciones abiertos");
        }

        var diasSinActividad = d.UltimaActividad is null ? (int?)null : d.Hoy.DayNumber - d.UltimaActividad.Value.DayNumber;
        if (d.WorkItemsTotales > 0 && (diasSinActividad is null || diasSinActividad > DiasSinActividadAmbar))
        {
            ambares.Add(diasSinActividad is null
                ? "Sin horas registradas"
                : $"Sin actividad desde hace {diasSinActividad} dias");
        }

        if (rojos.Count > 0)
        {
            return new ResultadoSemaforo(ColorSemaforo.Rojo, [.. rojos, .. ambares]);
        }
        if (ambares.Count > 0)
        {
            return new ResultadoSemaforo(ColorSemaforo.Ambar, ambares);
        }
        if (sinFechasPlan)
        {
            return new ResultadoSemaforo(ColorSemaforo.Gris, ["Faltan las fechas plan del proyecto"]);
        }
        return new ResultadoSemaforo(ColorSemaforo.Verde, []);
    }
}

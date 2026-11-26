using ClosedXML.Excel;
using GTE.Application.Interfaces;
using GTE.Infrastructure.Services;
using Xunit;

namespace GTE.Api.Tests;

/// <summary>Plantilla de carga masiva: se genera, se llena como lo haria una persona y se lee de vuelta.</summary>
public class PlantillaCargaWorkItemsTests
{
    private static readonly CatalogosCarga Catalogos = new(
        [new ProyectoCarga(1, "PROY01", "Proyecto uno")],
        [new ElementoCatalogoCarga(4, "Tarea"), new ElementoCatalogoCarga(5, "Bug")],
        [new ElementoCatalogoCarga(2, "Media")],
        [new ElementoCatalogoCarga(10, "Baja")],
        [new UsuarioCarga(7, "Maria Lopez", "maria@x.com", 3)]);

    private readonly PlantillaCargaWorkItemsClosedXml _plantilla = new();

    private byte[] LlenarPrimeraFila(Action<IXLWorksheet> llenar)
    {
        using var libro = new XLWorkbook(new MemoryStream(_plantilla.GenerarPlantilla(Catalogos)));
        llenar(libro.Worksheet("WorkItems"));
        using var salida = new MemoryStream();
        libro.SaveAs(salida);
        return salida.ToArray();
    }

    [Fact]
    public void LaPlantillaTraeLasTresHojasYListasConLosCatalogos()
    {
        using var libro = new XLWorkbook(new MemoryStream(_plantilla.GenerarPlantilla(Catalogos)));

        Assert.NotNull(libro.Worksheet("Instrucciones"));
        var captura = libro.Worksheet("WorkItems");
        var catalogos = libro.Worksheet("Catalogos");

        Assert.Equal("Proyecto", captura.Cell(1, 1).GetString());
        Assert.Equal("Horas", captura.Cell(1, 11).GetString());
        Assert.Equal("Descripcion avance", captura.Cell(1, 12).GetString());
        Assert.Equal("PROY01", catalogos.Cell(2, 1).GetString());
        Assert.Equal("Bug", catalogos.Cell(3, 4).GetString());
        Assert.True(captura.Cell(2, 1).HasDataValidation);   // lista de proyectos
        Assert.True(captura.Cell(2, 11).HasDataValidation);  // horas
    }

    [Fact]
    public void LeeUnaFilaLlenadaComoLoHaraUnaPersona()
    {
        var archivo = LlenarPrimeraFila(h =>
        {
            h.Cell(2, 1).Value = "PROY01";
            h.Cell(2, 2).Value = "Tarea";
            h.Cell(2, 3).Value = "Ajuste del reporte";
            h.Cell(2, 5).Value = "Media";
            h.Cell(2, 7).Value = "Maria Lopez";
            h.Cell(2, 8).Value = "Terminado";
            h.Cell(2, 9).Value = new DateTime(2026, 11, 2);
            h.Cell(2, 10).Value = "04/11/2026";   // texto, tambien se acepta
            h.Cell(2, 11).Value = 12.5;
            h.Cell(2, 12).Value = "Se ajusto el reporte";
        });

        var lectura = _plantilla.Leer(archivo);

        Assert.Empty(lectura.Errores);
        var fila = Assert.Single(lectura.Filas);
        Assert.Equal(2, fila.NumeroFila);
        Assert.Equal("Ajuste del reporte", fila.Titulo);
        Assert.Equal(new DateTime(2026, 11, 2), fila.FechaInicio);
        Assert.Equal(new DateTime(2026, 11, 4), fila.FechaFin);
        Assert.Equal(12.5m, fila.Horas);
        Assert.Null(fila.Complejidad);
        Assert.Equal("Se ajusto el reporte", fila.DescripcionAvance);
    }

    [Fact]
    public void UnaFechaOUnNumeroIlegiblesSeConservanParaReportarlos()
    {
        var archivo = LlenarPrimeraFila(h =>
        {
            h.Cell(2, 3).Value = "Algo";
            h.Cell(2, 9).Value = "ayer";
            h.Cell(2, 11).Value = "muchas";
        });

        var fila = Assert.Single(_plantilla.Leer(archivo).Filas);
        Assert.Null(fila.FechaInicio);
        Assert.Equal("ayer", fila.FechaInicioOriginal);
        Assert.Null(fila.Horas);
        Assert.Equal("muchas", fila.HorasOriginal);
    }

    [Fact]
    public void UnaFormulaRechazaElArchivoCompleto()
    {
        var archivo = LlenarPrimeraFila(h =>
        {
            h.Cell(2, 3).Value = "Algo";
            h.Cell(2, 11).FormulaA1 = "=1+1";
        });

        var lectura = _plantilla.Leer(archivo);
        Assert.Empty(lectura.Filas);
        Assert.Contains(lectura.Errores, e => e.Contains("formula"));
    }

    [Fact]
    public void UnEncabezadoCambiadoSeRechaza()
    {
        var archivo = LlenarPrimeraFila(h =>
        {
            h.Cell(1, 3).Value = "Nombre";
            h.Cell(2, 3).Value = "Algo";
        });

        Assert.Contains(_plantilla.Leer(archivo).Errores, e => e.Contains("Titulo"));
    }

    [Fact]
    public void UnArchivoQueNoEsExcelOUnLibroVacioSeRechazan()
    {
        Assert.Single(_plantilla.Leer("id,nombre\n1,a"u8.ToArray()).Errores);
        Assert.Single(_plantilla.Leer([0x50, 0x4B, 0x03, 0x04, 0x00]).Errores);   // zip falso
        Assert.Contains(_plantilla.Leer(_plantilla.GenerarPlantilla(Catalogos)).Errores, e => e.Contains("no tiene filas"));
    }

    [Fact]
    public void MasDe500FilasSeRechazan()
    {
        var archivo = LlenarPrimeraFila(h =>
        {
            for (var fila = 2; fila <= 503; fila++)
            {
                h.Cell(fila, 3).Value = $"Item {fila}";
            }
        });

        Assert.Contains(_plantilla.Leer(archivo).Errores, e => e.Contains("500"));
    }
}

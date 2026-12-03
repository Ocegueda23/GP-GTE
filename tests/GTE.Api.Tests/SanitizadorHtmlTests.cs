using GTE.Infrastructure.Services;
using Xunit;

namespace GTE.Api.Tests;

/// <summary>
/// Marcado que el editor enriquecido produce (interlineado, color, lista con casillas) y que
/// el sanitizador debe conservar; cualquier otro estilo o input se sigue neutralizando.
/// </summary>
public class SanitizadorHtmlTests
{
    private readonly SanitizadorHtmlGanss _sanitizador = new();

    [Fact]
    public void ConservaInterlineadoDelParrafo()
    {
        var limpio = _sanitizador.Sanitizar("<p style=\"line-height: 1.5\">Hola</p>");

        Assert.Contains("line-height: 1.5", limpio);
    }

    [Fact]
    public void DescartaEstilosNoPermitidos()
    {
        var limpio = _sanitizador.Sanitizar("<p style=\"line-height: 2; position: fixed\">Hola</p>");

        Assert.Contains("line-height: 2", limpio);
        Assert.DoesNotContain("position", limpio);
    }

    [Fact]
    public void ConservaColorDeLetra()
    {
        var limpio = _sanitizador.Sanitizar("<p><span style=\"color: #c62828\">Rojo</span></p>");

        // El sanitizador normaliza el hexadecimal a rgba; el navegador lo lee igual.
        Assert.Contains("style=\"color: rgba(198, 40, 40, 1)\"", limpio);
    }

    [Fact]
    public void ConservaListaConCasillasConSuTexto()
    {
        const string html =
            "<ul data-type=\"taskList\"><li data-checked=\"true\" data-type=\"taskItem\">"
            + "<label><input type=\"checkbox\" checked=\"checked\"><span></span></label>"
            + "<div><p>Hecho</p></div></li></ul>";

        var limpio = _sanitizador.Sanitizar(html);

        Assert.Contains("data-type=\"taskList\"", limpio);
        Assert.Contains("data-checked=\"true\"", limpio);
        Assert.Contains("type=\"checkbox\"", limpio);
        Assert.Contains("checked", limpio);
        Assert.Contains("<div><p>Hecho</p></div>", limpio);
    }

    [Fact]
    public void ConvierteCualquierInputEnCasilla()
    {
        var limpio = _sanitizador.Sanitizar("<p><input type=\"password\" name=\"clave\"></p>");

        Assert.Contains("type=\"checkbox\"", limpio);
        Assert.DoesNotContain("password", limpio);
        Assert.DoesNotContain("name=", limpio);
    }
}

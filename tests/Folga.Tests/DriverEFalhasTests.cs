using Folga.Core;

namespace Folga.Tests;

public class DriverEFalhasTests
{
    [Theory]
    [InlineData("32.0.15.6094", "560.94")]
    [InlineData("31.0.15.3713", "537.13")]
    public void TraduzAVersaoDaNvidia(string windows, string esperado) => Assert.Equal(esperado, Driver.VersaoDaNvidia(windows));

    [Fact]
    public void MontaAPaginaELeAVersaoDaAmd()
    {
        Assert.EndsWith("radeon-rx-7000-series/amd-radeon-rx-7800-xt.html", Driver.PaginaDaAmd("AMD Radeon RX 7800 XT"));
        Assert.Null(Driver.PaginaDaAmd("AMD Radeon(TM) Graphics"));
        const string html = "<a href=\"https://drivers.amd.com/drivers/whql-amd-software-adrenalin-edition-24.9.1-win11-sep.exe\">" +
                            "<a href=\"https://drivers.amd.com/drivers/whql-amd-software-adrenalin-edition-24.12.1-win11-dec.exe\">";
        Assert.Equal("24.12.1", Driver.VersaoNaPaginaDaAmd(html));
        Assert.Null(Driver.VersaoNaPaginaDaAmd("acesso negado"));
        Assert.True(Driver.MaisNova("24.12.1", "24.9.1"));
        Assert.False(Driver.MaisNova("560.94", "561.09"));
    }

    [Fact]
    public void InstalaOPawnIoPelaFonteOficialSemJanela() =>
        Assert.Contains("--id namazso.PawnIO --exact --source winget --silent", PawnIo.ArgumentosDoWinget);

    [Theory]
    [InlineData("Temperature", 60.4f, "60 °C")]
    [InlineData("SmallData", 1709f, "1,7 GB")]
    [InlineData("SmallData", 132f, "132 MB")]
    [InlineData("Throughput", 33713600f, "32,2 MB/s")]
    public void MostraSensorComUnidade(string tipo, float valor, string esperado) =>
        Assert.Equal(esperado.Replace(",", System.Globalization.CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator),
                     Medidas.Formatar(tipo, valor));

    [Fact]
    public void SoReiniciaQuemPrecisaENenhumDoBoost()
    {
        Assert.Equal(Efeito.Reiniciar, Otimizador.Todas.Single(o => o.Id == "hags").Efeito);
        Assert.DoesNotContain(Boost.Recomendados, o => o.Efeito == Efeito.Reiniciar);
    }

    [Fact]
    public void RelatorioNaoLevaNomeDeUsuarioNemDoPc()
    {
        string limpo = Falhas.Limpar(@"em C:\Users\maria\Documents\x.cs no PC-DA-SALA por maria; C:\Users\outro\y",
                                     @"C:\Users\maria", "maria", "PC-DA-SALA");

        Assert.DoesNotContain("maria", limpo);
        Assert.DoesNotContain("outro", limpo);
        Assert.DoesNotContain("PC-DA-SALA", limpo);
        Assert.Contains("%USERPROFILE%", limpo);
    }

    [Fact]
    public void GuardaSoOsDezRelatoriosMaisNovos()
    {
        using var caixa = new Caixa();
        string pasta = Path.Combine(caixa.Pastas.Temp, "falhas");
        for (int i = 0; i < 13; i++)
        {
            Assert.NotNull(Falhas.Registrar(new InvalidOperationException("erro " + i), "teste", "contexto", pasta));
            Thread.Sleep(5);
        }

        Assert.Equal(10, Falhas.Listar(pasta).Count);
        Assert.Contains("erro 12", File.ReadAllText(Falhas.Listar(pasta)[0]));
        Falhas.Descartar(pasta);
        Assert.Empty(Falhas.Listar(pasta));
    }
}
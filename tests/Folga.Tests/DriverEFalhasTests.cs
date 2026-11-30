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


}
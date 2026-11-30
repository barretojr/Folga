using Folga.Core;

namespace Folga.Tests;

public class AtalhoTests
{
    [Theory]
    [InlineData("Ctrl+Alt+F9", Atalho.Ctrl | Atalho.Alt, 0x78u)]
    [InlineData("ctrl + shift + k", Atalho.Ctrl | Atalho.Shift, 0x4Bu)]
    [InlineData("Win+Home", Atalho.Win, 0x24u)]
    public void LeEEscreve(string texto, uint mods, uint tecla)
    {
        Assert.True(Atalho.Tentar(texto, out var a));
        Assert.Equal(new Atalho(mods, tecla), a);
        Assert.True(Atalho.Tentar(a.ToString(), out var volta));
        Assert.Equal(a, volta);
    }

    [Theory]
    [InlineData("")]
    [InlineData("K")]
    [InlineData("Shift+K")]
    [InlineData("Ctrl+Alt")]
    [InlineData("Ctrl+K+J")]
    [InlineData("Ctrl+Banana")]
    public void RecusaAtalhoQueAtrapalhariaADigitacaoOuInvalido(string texto) =>
        Assert.False(Atalho.Tentar(texto, out _));
}

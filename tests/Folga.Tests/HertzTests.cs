using Folga.Core;

namespace Folga.Tests;

public class HertzTests
{
    [Theory]
    [InlineData(@"\\?\HID#VID_046D&PID_C547&MI_00#x", "Logitech", "Logitech.GHUB")]
    [InlineData(@"\\?\HID#VID_1532&PID_00B6#x", "Razer", "RazerInc.RazerInstaller.Synapse4")]
    [InlineData(@"\\?\HID#VID_3151&PID_4015#x", "marca não reconhecida", null)]
    public void IdentificaAMarcaDoMouse(string dispositivo, string nome, string? winget)
    {
        var m = Hertz.Marca(dispositivo)!;
        Assert.Equal(nome, m.Nome);
        Assert.Equal(winget, m.Winget);
    }

    /// <summary>Só pergunta ao Windows se aceitaria; não muda a tela.</summary>
    [Fact]
    [Trait("Categoria", "Janela")]
    public void WindowsAceitaOsHertzAtuais()
    {
        Assert.True(Hertz.Aplicar(Monitores.Principal().Atual, gravar: false, soTestar: true));
        Assert.False(Hertz.Aplicar(997, gravar: false, soTestar: true));
    }
}

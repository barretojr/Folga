using Folga.Core;

namespace Folga.Tests;

public class OtimizacoesTests
{
    [Fact]
    public void CadaAjusteTemCopiaPropriaENadaDeSegurancaEMexido()
    {
        var todas = Otimizador.Todas;

        Assert.Equal(todas.Length, todas.Select(o => o.Id).Distinct().Count());
        Assert.All(todas, o => Assert.Equal(o.Valores.Length, o.Valores.Select(v => v.Nome).Distinct().Count()));
        Assert.DoesNotContain(todas.SelectMany(o => o.Valores),
            v => new[] { "Defender", "WindowsUpdate", @"Policies\System", "DeviceGuard" }.Any(p => v.Caminho.Contains(p, StringComparison.OrdinalIgnoreCase)));
    }
}

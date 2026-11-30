using Folga.Core;

namespace Folga.Tests;

public class FerramentasTests
{
    [Fact]
    public void BoostSoTemAjustesSemAdministrador()
    {
        Assert.NotEmpty(Boost.Recomendados);
        Assert.DoesNotContain(Boost.Recomendados, o => o.PrecisaAdmin);
    }

    [Fact]
    public void ComandoDeInstalacaoSoAceitaOCatalogo()
    {
        var falso = new AppParaInstalar("x & del /q *", "x", "x");
        var comando = Instalador.ComandoInstalar(@"C:\w\winget.exe", [Instalador.Catalogo[0], falso]);

        Assert.StartsWith("for %a in (Google.Chrome) do ", comando);
        Assert.Contains("--id %a --exact", comando);
        Assert.DoesNotContain("del", comando);
        Assert.All(Instalador.Catalogo, a => Assert.Matches(@"^[A-Za-z0-9.+\-]+$", a.Id));
        const string longo = @"C:\Program Files\WindowsApps\Microsoft.DesktopAppInstaller_1.0.0.0_x64__8wekyb3d8bbwe\winget.exe";
        Assert.True(Instalador.ComandoInstalar(longo, Instalador.Catalogo).Length < 8000);
    }

    [Theory]
    [InlineData(980, 1000)]
    [InlineData(3700, 4000)]
    [InlineData(7400, 8000)]
    [InlineData(128, 125)]
    public void ArredondaATaxaDoMouse(double medido, int esperado) => Assert.Equal(esperado, Monitores.TaxaDoMouse(medido));

    [Fact]
    [Trait("Categoria", "Janela")] // precisa de uma tela de verdade
    public void LeOsHertzDaTela()
    {
        var (atual, maximo, largura, _) = Monitores.Principal();
        Assert.InRange(atual, 24, 1000);
        Assert.True(maximo >= atual && largura >= 640);
    }

    /// <summary>Só roda quando pedido, porque usa a internet.</summary>
    [Fact]
    public async Task MedeVelocidadeDeVerdade()
    {
        if (Environment.GetEnvironmentVariable("FOLGA_TESTE_REDE") != "1") return;
        double desce = await Velocidade.Medir(upload: false, segundos: 3);
        double sobe = await Velocidade.Medir(upload: true, segundos: 3);
        Console.WriteLine($"download {desce:0} Mbps, upload {sobe:0} Mbps");
        Assert.True(desce > 1 && sobe > 0.5, $"download {desce}, upload {sobe}");
    }
}

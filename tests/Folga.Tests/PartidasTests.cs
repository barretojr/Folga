using Folga.Core;

namespace Folga.Tests;

public class PartidasTests
{
    private static Amostra Segundo(int i) => new("jogo", 80 + i % 20, 40, 60, 60, 4500, 99, 70, 1900, 0.5, 0.5);

    [Fact]
    public void GuardaAPartidaComResumoSugestaoECsv()
    {
        using var c = new Caixa();
        var partidas = new Partidas(Path.Combine(c.Raiz, "partidas"));
        var amostras = Enumerable.Range(0, 100).Select(Segundo).ToList();
        var diagnostico = Gargalo.Avaliar(amostras, 240)!;

        var guardada = partidas.Guardar(amostras, diagnostico, new DateTime(2026, 11, 30, 20, 0, 0), 240)!;

        var lida = Assert.Single(partidas.Ler());
        Assert.Equal(("jogo", 100, 89.5, 99.0, "20261130-200000.csv"), (lida.Jogo, lida.Segundos, lida.FpsMedio, lida.Gpu, lida.Arquivo));
        Assert.Contains("Desempenho", Assert.Single(lida.Sugestoes));
        var linhas = File.ReadAllLines(partidas.CaminhoDe(guardada));
        Assert.Equal(101, linhas.Length);
        Assert.Equal("1,80,40,60,60,4500,99,70,1900,0.5,0.5,0,0", linhas[1]);

        partidas.Apagar(guardada);
        Assert.Empty(partidas.Ler());
        Assert.False(File.Exists(partidas.CaminhoDe(guardada)));
    }

    [Fact]
    public void SugestaoMudaQuandoOJogoJaAcompanhaOMonitor()
    {
        var diagnostico = new Diagnostico("jogo", 100, 143, [new(Limite.PlacaDeVideo, "", ""), new(Limite.SemDados, "", "")]);

        Assert.Contains("subir a qualidade", Assert.Single(Partidas.Sugerir(diagnostico, 144)));
        Assert.Contains("Desempenho", Assert.Single(Partidas.Sugerir(diagnostico, 240)));
    }

    [Fact]
    public void AtalhosPadraoSaoValidosEDiferentes()
    {
        var config = new Config();

        Assert.All(AtalhosDoApp.Acoes, a => Assert.True(Atalho.Tentar(a.Ler(config), out _) && a.Ler(config) == a.Padrao, a.Id));
        Assert.Equal(AtalhosDoApp.Acoes.Length, AtalhosDoApp.Acoes.Select(a => a.Padrao).Distinct().Count());
        Assert.Equal("grupo", AtalhosDoApp.QuemUsa(config, "ctrl+alt+f10", "painel")?.Id);
        Assert.Null(AtalhosDoApp.QuemUsa(config, "Ctrl+Alt+F9", "painel"));
        Assert.Null(AtalhosDoApp.QuemUsa(config, "", "painel"));
    }
}

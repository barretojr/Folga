using Folga.Core;

namespace Folga.Tests;

public class HistoricoDeFpsTests
{
    private static readonly Jogo Corrida = new("Steam", "Corrida", @"D:\Jogos\Corrida", null);
    private static readonly PecasDoPc Pc = new("CPU", "GPU", 12, 16, 1920, 1080, 144, "1.0");

    [Fact]
    public void SoContaProgramaDeDentroDaPastaDoJogo()
    {
        var biblioteca = new Biblioteca([], [Corrida]);
        Jogo? Achar(string processo, string? caminho) =>
            HistoricoDeFps.AcharJogo(processo, caminho, biblioteca, _ => ["corrida-win64"]);

        Assert.Equal(Corrida, Achar("corrida", @"D:\Jogos\Corrida\bin\corrida.exe"));
        Assert.Equal(Corrida, Achar("Corrida-Win64", null));
        Assert.Null(Achar("chrome", @"C:\Program Files\Chrome\chrome.exe"));
        Assert.Null(Achar("outro", null));
        Assert.Null(Achar("CorridaLauncher", @"D:\Jogos\Corrida\CorridaLauncher.exe"));
        Assert.Null(Achar("LeagueClientUx", @"D:\Jogos\Corrida\LeagueClientUx.exe"));
    }

    [Fact]
    public void PartidaCurtaNaoEGuardadaEOResumoPesaPeloTempo()
    {
        var curta = new ColetaDeFps(Corrida);
        for (int i = 0; i < 59; i++) curta.Adicionar(100, 60);
        curta.Adicionar(2, 1);
        Assert.Null(curta.Fechar(Pc, "1.0"));

        SessaoDeFps Partida(int segundos, double fps)
        {
            var coleta = new ColetaDeFps(Corrida);
            for (int i = 0; i < segundos; i++) coleta.Adicionar(fps, fps / 2);
            return coleta.Fechar(Pc, "1.0")!;
        }

        using var c = new Caixa();
        string arquivo = Path.Combine(c.Raiz, "fps.jsonl");
        HistoricoDeFps.Anotar(Partida(60, 60), arquivo);
        File.AppendAllText(arquivo, "linha estragada" + Environment.NewLine);
        HistoricoDeFps.Anotar(Partida(180, 100), arquivo);

        var lidas = HistoricoDeFps.Ler(arquivo);
        Assert.Equal(2, lidas.Count);
        Assert.Equal(Pc, lidas[0].Pc);
        Assert.Equal(new FpsDoJogo("Corrida", 90, 45, 2, 240), HistoricoDeFps.Resumir(lidas, "Corrida"));
        Assert.Null(HistoricoDeFps.Resumir(lidas, "Outro"));

        HistoricoDeFps.Apagar(arquivo);
        Assert.Empty(HistoricoDeFps.Ler(arquivo));
    }
}

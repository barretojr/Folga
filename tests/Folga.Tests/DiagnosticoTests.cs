using Folga.Core;

namespace Folga.Tests;

public class DiagnosticoTests
{
    private static readonly DateTime Hoje = new(2026, 12, 14);

    private static List<string> Titulos(RetratoDoPc r) => AnaliseDoPc.Problemas(r).Select(p => p.Titulo).ToList();

    private static Pente Ram(int mhz, int maximo) => new("A2", "", "", 8L << 30, mhz, maximo);

    [Fact]
    public void MemoriaAbaixoDoPenteEAvisadaENuncaDadaComoCerta()
    {
        var lenta = new RetratoDoPc { Pentes = [Ram(4800, 6000), Ram(4800, 6000)] };

        Assert.Contains("Memória abaixo da velocidade do pente", Titulos(lenta));
        Assert.Contains("Memória possivelmente sem o perfil de fábrica", Titulos(new RetratoDoPc { Pentes = [Ram(4800, 4800), Ram(4800, 4800)] }));
        Assert.DoesNotContain(AnaliseDoPc.JaEstaCerto(lenta, null), c => c.Contains("XMP"));
    }

    [Fact]
    public void LigacaoDaPlacaEBiosSoEmComputadorDeMesa()
    {
        var pc = new RetratoDoPc
        {
            Agora = Hoje, Placa = "NVIDIA GeForce RTX 3060", Processador = "Intel(R) Core(TM) i7-13700K",
            Telas = [new("M", 1920, 1080, 144, 144, true, "Intel(R) UHD Graphics 770")],
            Nvidia = new PlacaNvidia(8, 16, 256, 12288), Bios = new DateTime(2023, 1, 10),
        };

        Assert.Equal(["Monitor ligado na placa-mãe", "BIOS anterior à correção da Intel", "Placa de vídeo em x8", "Resizable BAR desligado"],
                     Titulos(pc));
        Assert.Empty(Titulos(pc with { Notebook = true }));
        Assert.DoesNotContain("Resizable BAR desligado", Titulos(pc with { Placa = "NVIDIA GeForce RTX 2060" }));
        Assert.Empty(Titulos(new RetratoDoPc { Notebook = true, Pentes = [Ram(2666, 3200), Ram(2666, 3200)] }));
        Assert.Equal(["BIOS antiga"], Titulos(new RetratoDoPc { Agora = Hoje, Processador = "AMD Ryzen 5 3600", Bios = new DateTime(2019, 12, 2) }));
    }

    [Fact]
    public void LeARespostaDoNvidiaSmi()
    {
        const string memoria = "FB Memory Usage\n  Total : 12288 MiB\nBAR1 Memory Usage\n  Total  : 256 MiB\n";

        var placa = PlacaNvidia.Interpretar("16, 16, 12288\n", memoria)!;

        Assert.Equal(new PlacaNvidia(16, 16, 256, 12288), placa);
        Assert.False(placa.ReBar);
        Assert.Null(PlacaNvidia.Interpretar("[N/A], [N/A], 12288", "")!.ReBar);
        Assert.Null(PlacaNvidia.Interpretar("erro", ""));
    }

    [Fact]
    public void ContaEngasgosNoUltimoSegundoEComparaPartidas()
    {
        double[] quadros = [200, .. Enumerable.Repeat(10d, 100), 60, 40];

        var (pior, engasgos) = ContaDeQuadros.Tropecos(quadros);

        Assert.Equal((60, 2), (pior, engasgos)); // o de 200 ms é de antes do último segundo
        var antes = new Partida(Hoje, "Jogo", 60, 100, 50, null, null, 0, null, null, [], [], "a.csv", 90, 12);
        var depois = antes with { Inicio = Hoje.AddHours(1), FpsMedio = 120, Engasgos = 3 };
        Assert.Equal("Desde 14/12 00:00: FPS 100 → 120 · pior 1% 50 → 50 · engasgos por minuto 12 → 3", Partidas.Comparar(depois, [depois, antes]));
        Assert.Equal("", Partidas.Comparar(antes, [depois, antes]));
    }
}

public class MudancasTests
{
    [Fact]
    public void ListaSoOQueTemCopiaParaDesfazer()
    {
        using var caixa = new Caixa();
        string pasta = caixa.Pastas.Temp;
        Assert.Empty(Mudancas.Listar(pasta));

        File.WriteAllText(Path.Combine(pasta, "otimizacoes.json"), """{"modo-jogo|AutoGameModeEnabled":"0"}""");
        File.WriteAllText(Path.Combine(pasta, "dns.json"), "[]");

        var mudancas = Mudancas.Listar(pasta);
        Assert.Equal(["1 ajuste(s) do Windows", "DNS trocado"], mudancas.Select(m => m.Titulo));
        Assert.Equal("Modo de Jogo", mudancas[0].Detalhe);
    }

    [Fact]
    public void SoAcusaSobraQuandoOArquivoSumiuDeUmDiscoQueExiste()
    {
        string sistema = Environment.GetFolderPath(Environment.SpecialFolder.System);

        Assert.True(Inicializacao.Sobrou(Path.Combine(sistema, "nao-existe-folga.exe")));
        Assert.False(Inicializacao.Sobrou(Path.Combine(sistema, "cmd.exe")));
        Assert.False(Inicializacao.Sobrou("rundll32.exe")); // sem caminho não dá para saber
        Assert.False(Inicializacao.Sobrou(@"Q:\x\app.exe"));
    }
}

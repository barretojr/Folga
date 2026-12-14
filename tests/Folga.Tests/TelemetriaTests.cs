using System.Net;
using System.Text.Json;
using Folga.Core;

namespace Folga.Tests;

public class TelemetriaTests : IDisposable
{
    private readonly string _pasta = Path.Combine(Path.GetTempPath(), "folga-diag-" + Guid.NewGuid().ToString("N"));

    public TelemetriaTests() => Directory.CreateDirectory(_pasta);

    public void Dispose() => Directory.Delete(_pasta, recursive: true);

    private static Config Ligada() => new() { EnviarTelemetria = true, ServidorDeTelemetria = "https://folga.exemplo.invalid/" };

    private static readonly Maquina Pc = new("NVIDIA GeForce RTX 3060", 12L << 30, 16, 34_100_000_000, 1920, 1080, 144);

    private void Falha(string nome, string texto) => File.WriteAllText(Path.Combine(_pasta, nome + ".txt"), texto);

    [Fact]
    public async Task NadaSaiSemPermissaoOuSemServidor()
    {
        var servidor = new Servidor();
        using var cliente = new HttpClient(servidor);
        var casos = new[]
        {
            new Config(), // desligado de fábrica
            new Config { EnviarTelemetria = true, ServidorDeTelemetria = "https://x.invalid", UsarInternet = false },
            new Config { EnviarTelemetria = true, ServidorDeTelemetria = "http://exemplo.com" }, // sem https
            new Config { EnviarTelemetria = true, ServidorDeTelemetria = "ftp://exemplo.com" },
        };
        foreach (var c in casos) Assert.False(await Telemetria.EnviarSePermitido(cliente, c, Pc, "1.0.0", _pasta));

        Assert.Empty(servidor.Pedidos);
        Assert.All(casos, c => Assert.Equal("", c.IdDaInstalacao)); // nem o número é sorteado
    }

    [Fact]
    public void HttpSoValePara_ESteComputador()
    {
        Assert.True(Telemetria.Permitido(new Config { EnviarTelemetria = true, ServidorDeTelemetria = "http://localhost:5000" }, out var url));
        Assert.Equal("http://localhost:5000/v1/telemetria", url!.AbsoluteUri);
    }

    [Fact]
    public async Task EnviaPecasEFalhasNovasSemNomeDeUsuarioEUmaVezSo()
    {
        Falha("20260101-100000-000", @"Erro em C:\Users\Fulano\AppData\x.dll");
        Falha("20260102-100000-000", "Segunda falha");
        var servidor = new Servidor();
        using var cliente = new HttpClient(servidor);
        var config = Ligada();

        Assert.True(await Telemetria.EnviarSePermitido(cliente, config, Pc, "1.0.13", _pasta));

        Assert.Equal("https://folga.exemplo.invalid/v1/telemetria", servidor.Pedidos.Single().Url);
        string corpo = servidor.Pedidos.Single().Corpo;
        Assert.DoesNotContain("Fulano", corpo);
        using var json = JsonDocument.Parse(corpo);
        var raiz = json.RootElement;
        Assert.Equal(Telemetria.Esquema, raiz.GetProperty("esquema").GetInt32());
        Assert.Equal(config.IdDaInstalacao, raiz.GetProperty("instalacao").GetString());
        Assert.Equal(32, config.IdDaInstalacao.Length);
        Assert.Equal(12, raiz.GetProperty("maquina").GetProperty("vramGb").GetInt32());
        Assert.Equal(32, raiz.GetProperty("maquina").GetProperty("ramGb").GetInt32());
        Assert.Equal(2, raiz.GetProperty("falhas").GetArrayLength());
        Assert.Equal(new DateTime(2026, 1, 2, 10, 0, 0), config.TelemetriaEnviadaAte);

        // De novo, sem falha nova: o pacote vai sem falhas e o mesmo número de instalação.
        string id = config.IdDaInstalacao;
        Assert.True(await Telemetria.EnviarSePermitido(cliente, config, Pc, "1.0.13", _pasta));
        using var segundo = JsonDocument.Parse(servidor.Pedidos[1].Corpo);
        Assert.Equal(0, segundo.RootElement.GetProperty("falhas").GetArrayLength());
        Assert.Equal(id, config.IdDaInstalacao);
    }

    [Fact]
    public async Task SeOServidorRecusarAsFalhasFicamParaDepois()
    {
        Falha("20260101-100000-000", "Falha");
        using var cliente = new HttpClient(new Servidor(HttpStatusCode.InternalServerError));
        var config = Ligada();

        Assert.False(await Telemetria.EnviarSePermitido(cliente, config, Pc, "1.0.13", _pasta));
        Assert.Null(config.TelemetriaEnviadaAte);
    }

    [Fact]
    public async Task SemRedeNaoLanca()
    {
        using var cliente = new HttpClient(new Servidor(cai: true));
        Assert.False(await Telemetria.EnviarSePermitido(cliente, Ligada(), Pc, "1.0.13", _pasta));
    }

    [Fact]
    public void PreviaMostraOQueSaiEIgnoraArquivoQueNaoEFalha()
    {
        Falha("20260101-100000-000", "Falha");
        Falha("anotacao", "isto não é uma falha do Folga");
        var pacote = Telemetria.Montar(Ligada(), null, "1.0.13", _pasta);

        Assert.Single(pacote.Falhas);
        Assert.Null(pacote.Maquina);
        Assert.Contains("\"versao\": \"1.0.13\"", Telemetria.Previa(pacote));
    }

    [Fact]
    public async Task EnviaUsoPartidasERedesUmaVezSo()
    {
        var servidor = new Servidor();
        using var cliente = new HttpClient(servidor);
        var config = Ligada();
        Telemetria.Contar(config, "Painel");
        Telemetria.Contar(config, "Painel");
        var quando = new DateTime(2026, 1, 3, 20, 0, 0);
        var pc = new PecasDoPc("Ryzen 5 5600", "RTX 3060", 12, 32, 1920, 1080, 144, "1.2");
        var uso = new DadosDeUso("Ryzen 5 5600", "1.2", true, ["modo-jogo"],
            [new SessaoDeFps(quando, "Jogo", "Steam", 600, 90, 60, pc, "1.0.0")], [new ResultadoDeRede(quando, 300, 150, 12)]);

        Assert.True(await Telemetria.EnviarSePermitido(cliente, config, Pc, "1.0.13", _pasta, uso));

        using var json = JsonDocument.Parse(servidor.Pedidos[0].Corpo);
        var raiz = json.RootElement;
        Assert.Equal("Ryzen 5 5600", raiz.GetProperty("maquina").GetProperty("cpu").GetString());
        Assert.Equal(2, raiz.GetProperty("telas").GetProperty("Painel").GetInt32());
        Assert.Equal("Jogo", raiz.GetProperty("partidas")[0].GetProperty("jogo").GetString());
        Assert.Equal(300, raiz.GetProperty("redes")[0].GetProperty("desce").GetDouble());
        Assert.Empty(config.TelasAbertas);

        Assert.True(await Telemetria.EnviarSePermitido(cliente, config, Pc, "1.0.13", _pasta, uso));
        using var segundo = JsonDocument.Parse(servidor.Pedidos[1].Corpo);
        Assert.Equal(0, segundo.RootElement.GetProperty("partidas").GetArrayLength());
        Assert.Equal(0, segundo.RootElement.GetProperty("redes").GetArrayLength());
    }

    [Fact]
    public void ComOEnvioDesligadoNemAsTelasSaoContadas()
    {
        var config = new Config();
        Telemetria.Contar(config, "Painel");
        Assert.Empty(config.TelasAbertas);
    }

    private sealed class Servidor(HttpStatusCode codigo = HttpStatusCode.OK, bool cai = false) : HttpMessageHandler
    {
        public List<(string Url, string Corpo)> Pedidos { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage pedido, CancellationToken ct)
        {
            if (cai) throw new HttpRequestException("sem rede");
            Pedidos.Add((pedido.RequestUri!.AbsoluteUri, await pedido.Content!.ReadAsStringAsync(ct)));
            return new HttpResponseMessage(codigo);
        }
    }
}

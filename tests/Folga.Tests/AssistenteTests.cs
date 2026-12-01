using Folga.Core;

namespace Folga.Tests;

public class AssistenteTests
{
    private static readonly PedidoDeIa Pedido = new("geral", "Geral", "haiku", "dados");

    [Fact]
    public void LeARespostaEOGastoDoClaude()
    {
        var r = Ia.Interpretar(Pedido, """{"type":"result","is_error":false,"result":"**Resumo:** ok","total_cost_usd":0.0021,"usage":{"input_tokens":2,"cache_creation_input_tokens":754,"cache_read_input_tokens":0,"output_tokens":120}}""", "");

        Assert.Equal((true, "**Resumo:** ok", 756, 120, 0.0021), (r.Ok, r.Texto, r.Entrada, r.Saida, r.Dolares));
        Assert.False(Ia.Interpretar(Pedido, """{"is_error":true,"result":"Not logged in"}""", "").Ok);
        var quebrada = Ia.Interpretar(Pedido, "", "comando desconhecido");
        Assert.False(quebrada.Ok);
        Assert.Contains("comando desconhecido", quebrada.Texto);
    }

    [Fact]
    public void ChamaSemFerramentasNemConfiguracoesDaPessoa()
    {
        var args = Ia.Argumentos("modelo-inventado").ToList();

        Assert.Equal("haiku", args[args.IndexOf("--model") + 1]);
        Assert.Equal("", args[args.IndexOf("--tools") + 1]);
        Assert.Equal("", args[args.IndexOf("--setting-sources") + 1]);
        Assert.Contains("--strict-mcp-config", args);
    }

    [Fact]
    public void SoRodaSozinhaQuandoLigadaEDentroDoLimite()
    {
        using var c = new Caixa();
        var historico = new HistoricoDeIa(Path.Combine(c.Raiz, "ia.jsonl"));
        var agora = new DateTime(2026, 12, 1, 12, 0, 0);
        var config = new Config { IaLigada = true, IaAutomatica = true, IaAposPartida = true, IaLimiteDiario = 2 };
        Assert.True(HistoricoDeIa.PodeSozinha([], config, agora, depoisDePartida: false));
        Assert.False(HistoricoDeIa.PodeSozinha([], new Config(), agora, depoisDePartida: false));

        historico.Anotar(new RespostaDeIa(agora.AddHours(-1), "geral", "Geral", "haiku", true, "a", 700, 100, 0.001));
        Assert.False(HistoricoDeIa.PodeSozinha(historico.Ler(), config, agora, depoisDePartida: false));
        Assert.True(HistoricoDeIa.PodeSozinha(historico.Ler(), config, agora, depoisDePartida: true));

        historico.Anotar(new RespostaDeIa(agora, "jogos", "Jogos", "haiku", false, "falhou", 0, 0, 0));
        Assert.False(HistoricoDeIa.PodeSozinha(historico.Ler(), config, agora, depoisDePartida: true));
        var gasto = HistoricoDeIa.Gasto(historico.Ler(), agora);
        Assert.Equal((2, 2, 800, 0.001), (gasto.Hoje, gasto.NoMes, gasto.TokensHoje, gasto.DolaresNoMes));
    }

    [Fact]
    public void AchaOClaudeNaPastaDaPessoaEIgnoraCaminhoRelativo()
    {
        using var c = new Caixa();
        Assert.Null(Ia.AcharClaude(c.Raiz, c.Raiz, "."));

        string exe = c.Criar(Path.Combine(c.Raiz, ".local", "bin", "claude.exe"));
        Assert.Equal(exe, Ia.AcharClaude(c.Raiz, c.Raiz, ""));
    }

    [Fact]
    public void ConfiguracaoAntigaDoOverlayViraItensNovos()
    {
        Assert.Equal(["fps", "baixo1", "quadro", "tempo", "grafico", "cpu", "gpu", "ram", "cpu-temp", "gpu-temp"],
            Overlay.Migrar(["detalhe", "grafico", "uso", "temperatura"]));
        Assert.Equal(["media"], Overlay.Migrar(["media"]));
        Assert.All(Overlay.Padrao(), id => Assert.Contains(Overlay.Itens, i => i.Id == id));
    }

    [Fact]
    public void OverlayVaiParaOLugarENoTamanhoEscolhido()
    {
        Assert.Equal((4.0, 4.0), Overlay.Posicao(0, 1920, 1080, 100, 20, 4));
        Assert.Equal((910.0, 4.0), Overlay.Posicao(4, 1920, 1080, 100, 20, 4));
        Assert.Equal((910.0, 1056.0), Overlay.Posicao(5, 1920, 1080, 100, 20, 4));
        Assert.Equal((1816.0, 1056.0), Overlay.Posicao(3, 1920, 1080, 100, 20, 4));
        Assert.Equal((0.75, 1.0, 1.0), (Overlay.Escala(3), Overlay.Escala(1), Overlay.Escala(99)));
    }

    [Fact]
    public void SessaoDoOverlayRecomecaQuandoTrocaOJogo()
    {
        var conta = new ContaDaSessao();
        var inicio = new DateTime(2026, 12, 1, 20, 0, 0);
        conta.Adicionar("a", 100, inicio);
        conta.Adicionar("a", 60, inicio.AddSeconds(30));
        Assert.Equal((80.0, 60.0, 100.0, 30.0), (conta.Media, conta.Minimo, conta.Maximo, conta.Duracao.TotalSeconds));

        conta.Adicionar("b", 144, inicio.AddSeconds(40));
        Assert.Equal((144.0, 144.0, 0.0), (conta.Media, conta.Minimo, conta.Duracao.TotalSeconds));
    }
}

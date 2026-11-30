using System.Text.Json.Nodes;
using Folga.Core;

namespace Folga.Tests;

public class IaERedeTests
{
    private const long Gb = 1024L * 1024 * 1024;

    private static readonly RetratoDoPc Retrato = new()
    {
        Agora = new DateTime(2026, 11, 30, 20, 0, 0),
        Processador = "Ryzen 5",
        Memoria = new Memoria(16 * Gb, 4 * Gb, 20 * Gb, 22 * Gb),
        Apps = [new("Navegador", 2 * Gb)],
        Unidades = [new("C:", 100 * Gb, 200 * Gb), new("D:", 10 * Gb, 200 * Gb)],
        Telas = [new("Monitor", 1920, 1080, 60, 144, true)],
        Jogos = ["Um jogo"],
        Falhas = [$"algo: {Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)}\\x"],
    };

    private static JsonNode Pedir(ServidorMcp servidor, string pedido) => JsonNode.Parse(servidor.Responder(pedido)!)!;

    private static JsonNode Pedir(string pedido) => Pedir(new ServidorMcp(() => Retrato, "9.9.9"), pedido);

    private static string Chamar(ServidorMcp servidor, string nome, string argumentos) =>
        (string)Pedir(servidor, $$$"""{"jsonrpc":"2.0","id":1,"method":"tools/call","params":{"name":"{{{nome}}}","arguments":{{{argumentos}}}}}""")["result"]!["content"]![0]!["text"]!;

    [Fact]
    public void AnaliseEntregaOsProblemasEmOrdemComOCaminho()
    {
        var problemas = AnaliseDoPc.Problemas(Retrato);

        Assert.Equal(["Unidade D: com pouco espaço", "Memória quase no limite", "Monitor Monitor abaixo do máximo"], problemas.Select(p => p.Titulo));
        Assert.All(problemas, p => Assert.Equal(Gravidade.Alta, p.Gravidade));
        Assert.Contains("Navegador", problemas[1].Evidencia);
        Assert.Empty(AnaliseDoPc.Problemas(new RetratoDoPc()));
        Assert.Contains(AnaliseDoPc.FaltaSaber(Retrato, Assunto.Jogos), f => f.Contains("Ctrl+Alt+F8"));
        Assert.DoesNotContain(AnaliseDoPc.FaltaSaber(Retrato, Assunto.Espaco), f => f.Contains("Ctrl+Alt+F8"));
    }

    [Fact]
    public void RelatorioMudaComOFocoEFicaCurtoESemONomeDoUsuario()
    {
        string geral = RelatorioParaIa.Montar(Retrato, RelatorioParaIa.FocoDe("geral"));
        string espaco = RelatorioParaIa.Montar(Retrato, RelatorioParaIa.FocoDe("espaco"));

        Assert.Contains("## Como responder", geral);
        Assert.Contains("1. [alta] Unidade D:", geral);
        Assert.DoesNotContain("Monitor Monitor", espaco);
        Assert.DoesNotContain("Um jogo", geral);
        Assert.Contains("%USERPROFILE%", geral);
        Assert.DoesNotContain("Um jogo", RelatorioParaIa.Montar(Retrato, RelatorioParaIa.FocoDe("jogos")));
        Assert.Contains("monitores na taxa máxima", AnaliseDoPc.JaEstaCerto(Retrato with { Telas = [new("M", 1920, 1080, 144, 144, true)] }, null));
        Assert.Empty(AnaliseDoPc.JaEstaCerto(Retrato, Assunto.Jogos));
        Assert.DoesNotContain(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), geral);
        Assert.True(espaco.Length < geral.Length);
        Assert.True(RelatorioParaIa.TokensAproximados(geral) < 900);
    }

    [Fact]
    public void McpTemDuasFerramentasPedidosProntosELeUmaVezSo()
    {
        var inicio = Pedir("""{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-03-26"}}""");
        Assert.Equal("2025-03-26", (string?)inicio["result"]!["protocolVersion"]);
        Assert.Equal("folga", (string?)inicio["result"]!["serverInfo"]!["name"]);

        var lista = Pedir("""{"jsonrpc":"2.0","id":"a","method":"tools/list"}""")["result"]!["tools"]!.AsArray();
        Assert.Equal(["analisar", "detalhes"], lista.Select(f => (string?)f!["name"]));
        var prontos = Pedir("""{"jsonrpc":"2.0","id":2,"method":"prompts/list"}""")["result"]!["prompts"]!.AsArray();
        Assert.Equal(["geral", "jogos", "espaco", "internet"], prontos.Select(f => (string?)f!["name"]));
        var pronto = Pedir("""{"jsonrpc":"2.0","id":3,"method":"prompts/get","params":{"name":"jogos"}}""");
        Assert.Contains("foco \"jogos\"", (string)pronto["result"]!["messages"]![0]!["content"]!["text"]!);

        int leituras = 0;
        var servidor = new ServidorMcp(() => { leituras++; return Retrato; });
        Assert.Contains("## Problemas", Chamar(servidor, "analisar", "{}"));
        Assert.Contains("Um jogo", Chamar(servidor, "detalhes", """{"assunto":"jogos"}"""));
        Assert.Equal(1, leituras);
    }

    [Fact]
    public async Task McpIgnoraAvisosERecusaOQueNaoConhece()
    {
        Assert.Equal(-32601, (int)Pedir("""{"jsonrpc":"2.0","id":3,"method":"resources/list"}""")["error"]!["code"]!);
        Assert.Equal(-32602, (int)Pedir("""{"jsonrpc":"2.0","id":4,"method":"tools/call","params":{"name":"formatar"}}""")["error"]!["code"]!);
        Assert.Equal(-32602, (int)Pedir("""{"jsonrpc":"2.0","id":4,"method":"tools/call","params":{"name":"detalhes"}}""")["error"]!["code"]!);

        var saida = new StringWriter();
        await new ServidorMcp(() => Retrato).Rodar(new StringReader("""
            {"jsonrpc":"2.0","method":"notifications/initialized"}

            nada
            {"jsonrpc":"2.0","id":5,"method":"ping"}
            """), saida);
        var linhas = saida.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(2, linhas.Length);
        Assert.Contains("-32700", linhas[0]);
        Assert.Contains("\"id\":5", linhas[1]);
    }

    [Theory]
    [InlineData("claude-desktop", """{"preferences":{"a":1},"mcpServers":{"outro":{"command":"x"}}}""")]
    [InlineData("opencode", """{"model":"m","mcp":{"outro":{"type":"local"}}}""")]
    [InlineData("codex", "model = 'm'\n\n[mcp_servers.outro]\ncommand = 'x'\n\n[features]\nhooks = true\n")]
    public void ConectaEDesconectaSemApagarOQueJaHavia(string id, string antes)
    {
        using var c = new Caixa();
        var cliente = ConexaoComIa.Clientes(c.Raiz, Path.Combine(c.Raiz, "appdata")).First(x => x.Id == id);
        Directory.CreateDirectory(Path.GetDirectoryName(cliente.Arquivo)!);
        File.WriteAllText(cliente.Arquivo, antes);
        var comando = new ComandoDoMcp(@"C:\Program Files\Folga\Folga.Mcp.exe", []);

        Assert.False(ConexaoComIa.Conectado(cliente));
        Assert.Null(ConexaoComIa.Conectar(cliente, comando));
        Assert.Equal(antes, File.ReadAllText(cliente.Arquivo + ".antes-do-folga"));
        Assert.Null(ConexaoComIa.Conectar(cliente, comando));
        Assert.True(ConexaoComIa.Conectado(cliente));
        string com = File.ReadAllText(cliente.Arquivo);
        Assert.Contains("outro", com);
        Assert.Contains("Folga.Mcp.exe", com);
        if (id == "codex") Assert.Single(com.Split("[mcp_servers.folga]").Skip(1));

        Assert.Null(ConexaoComIa.Desconectar(cliente));
        Assert.False(ConexaoComIa.Conectado(cliente));
        string sem = File.ReadAllText(cliente.Arquivo);
        Assert.Contains("outro", sem);
        Assert.DoesNotContain("Folga.Mcp", sem);
        if (id == "codex") Assert.Contains("[features]", sem);
    }

    [Fact]
    public void ArquivoQueNaoEntendeFicaComoEstava()
    {
        using var c = new Caixa();
        var cliente = ConexaoComIa.Clientes(c.Raiz, c.Raiz).First(x => x.Id == "antigravity");
        Directory.CreateDirectory(Path.GetDirectoryName(cliente.Arquivo)!);
        File.WriteAllText(cliente.Arquivo, "{ // meu comentário\n }");

        Assert.NotNull(ConexaoComIa.Conectar(cliente, new ComandoDoMcp("x.exe", [])));
        Assert.Equal("{ // meu comentário\n }", File.ReadAllText(cliente.Arquivo));
    }

    [Fact]
    public void ComandoEscolheOServidorSeparadoQuandoExiste()
    {
        using var c = new Caixa();
        string app = Path.Combine(c.Raiz, "Folga.exe");
        Assert.Equal(["--mcp"], ConexaoComIa.ComandoPara(app).Argumentos);

        File.WriteAllText(Path.Combine(c.Raiz, "Folga.Mcp.exe"), "");
        var separado = ConexaoComIa.ComandoPara(app);
        Assert.Equal((Path.Combine(c.Raiz, "Folga.Mcp.exe"), 0), (separado.Programa, separado.Argumentos.Length));
        var claude = ConexaoComIa.Clientes(c.Raiz, c.Raiz).First(x => x.Id == "claude-code");
        Assert.Equal($"claude mcp add --scope user folga -- \"{separado.Programa}\"", ConexaoComIa.Trecho(claude, separado));
    }

    [Fact]
    public void HistoricoDeRedeGuardaOsUltimosEMarcaAHora()
    {
        using var c = new Caixa();
        var historico = new HistoricoDeRede(Path.Combine(c.Raiz, "rede.jsonl"));
        var agora = new DateTime(2026, 11, 30, 20, 0, 0);
        for (int i = 0; i < 103; i++) historico.Anotar(new ResultadoDeRede(agora.AddMinutes(i), i, 1, 10));

        var lidos = historico.Ler();
        Assert.Equal((100, 3.0, 102.0), (lidos.Count, lidos[0].Desce, lidos[^1].Desce));
        Assert.False(HistoricoDeRede.HoraDeTestar(null, agora, 0));
        Assert.True(HistoricoDeRede.HoraDeTestar(null, agora, 30));
        Assert.False(HistoricoDeRede.HoraDeTestar(agora.AddMinutes(-29), agora, 30));
        Assert.True(HistoricoDeRede.HoraDeTestar(agora.AddMinutes(-30), agora, 30));
        Assert.Equal(["agora", "há 5 min", "há 2 h", "há 3 d"],
            new[] { 0.0, 5, 150, 4400 }.Select(m => HistoricoDeRede.Ha(agora.AddMinutes(-m), agora)));
    }
}

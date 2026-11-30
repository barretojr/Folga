using System.Text.Json.Nodes;
using Folga.Core;

namespace Folga.Tests;

public class IaERedeTests
{
    private static readonly SecaoDoRelatorio[] Secoes =
    [
        new("pc", "Peças", "O que tem.", () => $"Pasta: {Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)}\\x"),
        new("quebrada", "Quebrada", "Falha.", () => throw new InvalidOperationException("sem acesso")),
    ];

    private static JsonNode Pedir(string pedido) => JsonNode.Parse(new ServidorMcp(Secoes, "9.9.9").Responder(pedido)!)!;

    [Fact]
    public void McpApresentaListaEResponde()
    {
        var inicio = Pedir("""{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-03-26"}}""");
        Assert.Equal("2025-03-26", (string?)inicio["result"]!["protocolVersion"]);
        Assert.Equal("folga", (string?)inicio["result"]!["serverInfo"]!["name"]);

        var lista = Pedir("""{"jsonrpc":"2.0","id":"a","method":"tools/list"}""")["result"]!["tools"]!.AsArray();
        Assert.Equal(["diagnostico_completo", "pc", "quebrada"], lista.Select(f => (string?)f!["name"]));

        var texto = (string)Pedir("""{"jsonrpc":"2.0","id":2,"method":"tools/call","params":{"name":"diagnostico_completo"}}""")["result"]!["content"]![0]!["text"]!;
        Assert.Contains("%USERPROFILE%", texto);
        Assert.DoesNotContain(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), texto);
        Assert.Contains("Não consegui ler: sem acesso", texto);
    }

    [Fact]
    public async Task McpIgnoraAvisosERecusaOQueNaoConhece()
    {
        Assert.Equal(-32601, (int)Pedir("""{"jsonrpc":"2.0","id":3,"method":"resources/list"}""")["error"]!["code"]!);
        Assert.Equal(-32602, (int)Pedir("""{"jsonrpc":"2.0","id":4,"method":"tools/call","params":{"name":"formatar"}}""")["error"]!["code"]!);

        var saida = new StringWriter();
        await new ServidorMcp(Secoes).Rodar(new StringReader("""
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

using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Folga.Core;

public sealed class ServidorMcp(IReadOnlyList<SecaoDoRelatorio>? secoes = null, string versao = "1.0.0")
{
    private const string ProtocoloPadrao = "2025-06-18";
    private const string Tudo = "diagnostico_completo";

    private static readonly JsonSerializerOptions Escrita = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private readonly IReadOnlyList<SecaoDoRelatorio> _secoes = secoes ?? RelatorioParaIa.Secoes;

    public static async Task RodarNoConsole(string versao)
    {
        var utf8 = new UTF8Encoding(false);
        using var entrada = new StreamReader(Console.OpenStandardInput(), utf8);
        await using var saida = new StreamWriter(Console.OpenStandardOutput(), utf8) { AutoFlush = true, NewLine = "\n" };
        Console.SetOut(Console.Error);
        await new ServidorMcp(versao: versao).Rodar(entrada, saida);
    }

    public async Task Rodar(TextReader entrada, TextWriter saida)
    {
        while (await entrada.ReadLineAsync() is { } linha)
        {
            if (linha.Trim().Length == 0) continue;
            if (Responder(linha) is { } resposta) await saida.WriteLineAsync(resposta);
        }
    }

    public string? Responder(string linha)
    {
        JsonObject? pedido;
        try { pedido = JsonNode.Parse(linha) as JsonObject; }
        catch (JsonException) { return Erro(null, -32700, "JSON inválido"); }
        if (pedido == null) return Erro(null, -32600, "Pedido inválido");

        var id = pedido["id"]?.DeepClone();
        string metodo = Texto(pedido["method"]);
        if (id == null) return null;

        var parametros = pedido["params"] as JsonObject;
        switch (metodo)
        {
            case "initialize":
                string protocolo = Texto(parametros?["protocolVersion"]);
                return Resultado(id, new JsonObject
                {
                    ["protocolVersion"] = protocolo.Length > 0 ? protocolo : ProtocoloPadrao,
                    ["capabilities"] = new JsonObject { ["tools"] = new JsonObject() },
                    ["serverInfo"] = new JsonObject { ["name"] = "folga", ["version"] = versao },
                    ["instructions"] = RelatorioParaIa.Orientacao,
                });
            case "ping":
                return Resultado(id, new JsonObject());
            case "tools/list":
                return Resultado(id, new JsonObject { ["tools"] = Ferramentas() });
            case "tools/call":
                string nome = Texto(parametros?["name"]);
                var escolhidas = nome == Tudo ? _secoes : _secoes.Where(s => s.Id == nome).ToList();
                if (escolhidas.Count == 0) return Erro(id, -32602, $"Ferramenta desconhecida: {nome}");
                string texto = string.Join("\n", escolhidas.Select(RelatorioParaIa.Ler));
                return Resultado(id, new JsonObject
                {
                    ["content"] = new JsonArray(new JsonObject { ["type"] = "text", ["text"] = texto }),
                });
            default:
                return Erro(id, -32601, $"Método desconhecido: {metodo}");
        }
    }

    private JsonArray Ferramentas()
    {
        JsonObject Ferramenta(string nome, string descricao) => new()
        {
            ["name"] = nome,
            ["description"] = descricao,
            ["inputSchema"] = new JsonObject { ["type"] = "object", ["properties"] = new JsonObject() },
            ["annotations"] = new JsonObject { ["readOnlyHint"] = true },
        };
        var lista = new JsonArray(Ferramenta(Tudo, "Todas as seções de uma vez: o retrato completo do computador."));
        foreach (var s in _secoes) lista.Add(Ferramenta(s.Id, $"{s.Titulo}. {s.Descricao}"));
        return lista;
    }

    private static string Texto(JsonNode? no) => no is JsonValue v && v.TryGetValue(out string? t) ? t : "";

    private static string Resultado(JsonNode id, JsonObject resultado) =>
        new JsonObject { ["jsonrpc"] = "2.0", ["id"] = id, ["result"] = resultado }.ToJsonString(Escrita);

    private static string Erro(JsonNode? id, int codigo, string mensagem) =>
        new JsonObject
        {
            ["jsonrpc"] = "2.0",
            ["id"] = id,
            ["error"] = new JsonObject { ["code"] = codigo, ["message"] = mensagem },
        }.ToJsonString(Escrita);
}

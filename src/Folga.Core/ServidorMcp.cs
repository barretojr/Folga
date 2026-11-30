using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Folga.Core;

public sealed class ServidorMcp(Func<RetratoDoPc>? ler = null, string versao = "1.0.0")
{
    private const string ProtocoloPadrao = "2025-06-18";
    private const string Analisar = "analisar", Detalhes = "detalhes";
    private static readonly TimeSpan Validade = TimeSpan.FromSeconds(60);

    private static readonly JsonSerializerOptions Escrita = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private readonly Func<RetratoDoPc> _ler = ler ?? RetratoDoPc.Ler;
    private RetratoDoPc? _retrato;
    private DateTime _lidoEm;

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
        string nome = Texto(parametros?["name"]);
        switch (metodo)
        {
            case "initialize":
                string protocolo = Texto(parametros?["protocolVersion"]);
                return Resultado(id, new JsonObject
                {
                    ["protocolVersion"] = protocolo.Length > 0 ? protocolo : ProtocoloPadrao,
                    ["capabilities"] = new JsonObject { ["tools"] = new JsonObject(), ["prompts"] = new JsonObject() },
                    ["serverInfo"] = new JsonObject { ["name"] = "folga", ["version"] = versao },
                    ["instructions"] = "Para perguntas sobre este PC, chame \"analisar\" uma vez e siga o formato que ela traz.",
                });
            case "ping":
                return Resultado(id, new JsonObject());
            case "tools/list":
                return Resultado(id, new JsonObject { ["tools"] = Ferramentas() });
            case "tools/call":
                var argumentos = parametros?["arguments"] as JsonObject;
                if (nome == Analisar) return Conteudo(id, RelatorioParaIa.Montar(Retrato(), RelatorioParaIa.FocoDe(Texto(argumentos?["foco"]))));
                if (nome == Detalhes)
                {
                    string assunto = Texto(argumentos?["assunto"]);
                    return RelatorioParaIa.Secoes.Any(s => s.Id == assunto)
                        ? Conteudo(id, RelatorioParaIa.Detalhe(Retrato(), assunto))
                        : Erro(id, -32602, "Assunto desconhecido: " + assunto);
                }
                return Erro(id, -32602, "Ferramenta desconhecida: " + nome);
            case "prompts/list":
                return Resultado(id, new JsonObject
                {
                    ["prompts"] = new JsonArray(RelatorioParaIa.Focos.Select(f =>
                        (JsonNode)new JsonObject { ["name"] = f.Id, ["description"] = f.Pedido }).ToArray()),
                });
            case "prompts/get":
                if (RelatorioParaIa.Focos.FirstOrDefault(f => f.Id == nome) is not { } foco)
                    return Erro(id, -32602, "Pedido pronto desconhecido: " + nome);
                return Resultado(id, new JsonObject
                {
                    ["messages"] = new JsonArray(new JsonObject
                    {
                        ["role"] = "user",
                        ["content"] = new JsonObject
                        {
                            ["type"] = "text",
                            ["text"] = $"{foco.Pedido} Chame a ferramenta analisar do Folga com foco \"{foco.Id}\" e responda no formato que ela pede.",
                        },
                    }),
                });
            default:
                return Erro(id, -32601, "Método desconhecido: " + metodo);
        }
    }

    private RetratoDoPc Retrato()
    {
        if (_retrato == null || DateTime.UtcNow - _lidoEm > Validade) (_retrato, _lidoEm) = (_ler(), DateTime.UtcNow);
        return _retrato;
    }

    private static JsonArray Ferramentas()
    {
        static JsonObject Ferramenta(string nome, string descricao, string parametro, IEnumerable<string> opcoes, bool obrigatorio)
        {
            var esquema = new JsonObject
            {
                ["type"] = "object",
                ["properties"] = new JsonObject
                {
                    [parametro] = new JsonObject { ["type"] = "string", ["enum"] = new JsonArray(opcoes.Select(o => (JsonNode)o).ToArray()) },
                },
            };
            if (obrigatorio) esquema["required"] = new JsonArray(parametro);
            return new JsonObject
            {
                ["name"] = nome,
                ["description"] = descricao,
                ["inputSchema"] = esquema,
                ["annotations"] = new JsonObject { ["readOnlyHint"] = true },
            };
        }

        return new JsonArray(
            Ferramenta(Analisar, "Diagnóstico curto deste PC: problemas já encontrados, como resolver cada um e como responder. Comece por aqui; costuma bastar.",
                "foco", RelatorioParaIa.Focos.Select(f => f.Id), obrigatorio: false),
            Ferramenta(Detalhes, "Lista completa de um assunto, só se a análise não responder.",
                "assunto", RelatorioParaIa.Secoes.Select(s => s.Id), obrigatorio: true));
    }

    private static string Texto(JsonNode? no) => no is JsonValue v && v.TryGetValue(out string? t) ? t : "";

    private static string Conteudo(JsonNode id, string texto) =>
        Resultado(id, new JsonObject { ["content"] = new JsonArray(new JsonObject { ["type"] = "text", ["text"] = texto }) });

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

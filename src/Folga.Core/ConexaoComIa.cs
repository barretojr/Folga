using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Folga.Core;

public enum FormatoDeIa { Comando, McpServers, Codex, OpenCode }

public sealed record ComandoDoMcp(string Programa, string[] Argumentos);

public sealed record ClienteDeIa(string Id, string Nome, FormatoDeIa Formato, string Arquivo, string PastaDoCliente);

public static partial class ConexaoComIa
{
    private const string Nome = "folga";
    private static readonly JsonSerializerOptions Indentado = new()
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static ComandoDoMcp ComandoPara(string executavel)
    {
        string separado = Path.Combine(Path.GetDirectoryName(executavel)!, "Folga.Mcp.exe");
        return File.Exists(separado) ? new(separado, []) : new(executavel, ["--mcp"]);
    }

    public static ClienteDeIa[] Clientes(string? perfil = null, string? appData = null)
    {
        perfil ??= Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        appData ??= Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        return
        [
            new("claude-code", "Claude Code", FormatoDeIa.Comando, "", Path.Combine(perfil, ".claude")),
            new("claude-desktop", "Claude (app)", FormatoDeIa.McpServers, Path.Combine(appData, "Claude", "claude_desktop_config.json"), Path.Combine(appData, "Claude")),
            new("codex", "Codex", FormatoDeIa.Codex, Path.Combine(perfil, ".codex", "config.toml"), Path.Combine(perfil, ".codex")),
            new("antigravity", "Antigravity", FormatoDeIa.McpServers, Path.Combine(perfil, ".gemini", "config", "mcp_config.json"), Path.Combine(perfil, ".gemini")),
            new("opencode", "opencode", FormatoDeIa.OpenCode, Path.Combine(perfil, ".config", "opencode", "opencode.json"), Path.Combine(perfil, ".config", "opencode")),
        ];
    }

    public static bool Instalado(ClienteDeIa cliente) => Directory.Exists(cliente.PastaDoCliente);

    public static string Trecho(ClienteDeIa cliente, ComandoDoMcp comando) => cliente.Formato switch
    {
        FormatoDeIa.Comando => $"claude mcp add --scope user {Nome} -- \"{comando.Programa}\"" + string.Concat(comando.Argumentos.Select(a => " " + a)),
        FormatoDeIa.Codex => BlocoDoCodex(comando),
        FormatoDeIa.OpenCode => new JsonObject { ["mcp"] = new JsonObject { [Nome] = EntradaDoOpenCode(comando) } }.ToJsonString(Indentado),
        _ => new JsonObject { ["mcpServers"] = new JsonObject { [Nome] = EntradaPadrao(comando) } }.ToJsonString(Indentado),
    };

    public static bool Conectado(ClienteDeIa cliente)
    {
        try
        {
            if (cliente.Formato == FormatoDeIa.Comando || !File.Exists(cliente.Arquivo)) return false;
            string texto = File.ReadAllText(cliente.Arquivo);
            if (cliente.Formato == FormatoDeIa.Codex) return SecaoDoCodex().IsMatch(texto);
            return (LerJson(texto)?[Chave(cliente)] as JsonObject)?.ContainsKey(Nome) == true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { return false; }
    }

    public static string? Conectar(ClienteDeIa cliente, ComandoDoMcp comando) => Mudar(cliente, comando);

    public static string? Desconectar(ClienteDeIa cliente) => Mudar(cliente, null);

    private static string? Mudar(ClienteDeIa cliente, ComandoDoMcp? comando)
    {
        if (cliente.Formato == FormatoDeIa.Comando) return "Copie o comando e rode no terminal.";
        try
        {
            string arquivo = cliente.Arquivo;
            if (cliente.Formato == FormatoDeIa.OpenCode && !File.Exists(arquivo) && File.Exists(arquivo + "c"))
                return "O opencode deste PC usa opencode.jsonc. Copie o trecho e cole nele.";

            Directory.CreateDirectory(Path.GetDirectoryName(arquivo)!);
            if (!Config.PodeGravar(arquivo)) return "O arquivo de configuração é um link; não vou gravar por ele.";
            string antes = File.Exists(arquivo) ? File.ReadAllText(arquivo) : "";

            string depois;
            if (cliente.Formato == FormatoDeIa.Codex)
            {
                string limpo = SecaoDoCodex().Replace(antes, "").TrimEnd();
                depois = comando == null ? limpo + "\n" : (limpo.Length == 0 ? "" : limpo + "\n\n") + BlocoDoCodex(comando) + "\n";
            }
            else
            {
                var raiz = antes.Trim().Length == 0 ? [] : LerJson(antes);
                if (raiz == null) return "Não entendi o arquivo de configuração. Copie o trecho e cole à mão.";
                if (raiz[Chave(cliente)] is not JsonObject servidores)
                {
                    if (raiz[Chave(cliente)] != null) return "Não entendi o arquivo de configuração. Copie o trecho e cole à mão.";
                    raiz[Chave(cliente)] = servidores = [];
                }
                if (comando == null) servidores.Remove(Nome);
                else servidores[Nome] = cliente.Formato == FormatoDeIa.OpenCode ? EntradaDoOpenCode(comando) : EntradaPadrao(comando);
                depois = raiz.ToJsonString(Indentado) + "\n";
            }

            string copia = arquivo + ".antes-do-folga";
            if (antes.Length > 0 && Config.PodeGravar(copia)) File.WriteAllText(copia, antes);
            File.WriteAllText(arquivo, depois, new UTF8Encoding(false));
            return null;
        }
        catch (JsonException) { return "O arquivo tem comentários ou um erro de formato. Copie o trecho e cole à mão."; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return "Não consegui gravar: " + e.Message; }
    }

    private static string Chave(ClienteDeIa cliente) => cliente.Formato == FormatoDeIa.OpenCode ? "mcp" : "mcpServers";

    private static JsonObject? LerJson(string texto) => JsonNode.Parse(texto) as JsonObject;

    private static JsonObject EntradaPadrao(ComandoDoMcp c) => new()
    {
        ["command"] = c.Programa,
        ["args"] = new JsonArray(c.Argumentos.Select(a => (JsonNode)a).ToArray()),
    };

    private static JsonObject EntradaDoOpenCode(ComandoDoMcp c) => new()
    {
        ["type"] = "local",
        ["command"] = new JsonArray(c.Argumentos.Prepend(c.Programa).Select(a => (JsonNode)a).ToArray()),
        ["enabled"] = true,
    };

    private static string BlocoDoCodex(ComandoDoMcp c)
    {
        static string Toml(string s) => s.Contains('\'') ? JsonSerializer.Serialize(s) : $"'{s}'";
        return $"[mcp_servers.{Nome}]\ncommand = {Toml(c.Programa)}\nargs = [{string.Join(", ", c.Argumentos.Select(Toml))}]";
    }

    [GeneratedRegex(@"^\[mcp_servers\.folga(\.[^\]]*)?\][^\n]*(\n(?!\s*\[)[^\n]*)*\n?", RegexOptions.Multiline)]
    private static partial Regex SecaoDoCodex();
}

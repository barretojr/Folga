using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Folga.Core;

/// <summary>Uma versão mais nova publicada no GitHub.</summary>
public sealed record Novidade(Version Versao, string Pagina, string? Instalador, string? Portatil, string? Somas);

/// <summary>
/// Procura e baixa versões nas releases do GitHub. Só aceita arquivos do próprio repositório e só entrega
/// o que bate com o SHA256SUMS.txt da release. Veja docs/atualizacao.md.
/// </summary>
public static class Atualizacao
{
    public const string Repositorio = "https://github.com/barretojr/Folga";
    private const string Ultima = "https://api.github.com/repos/barretojr/Folga/releases/latest";
    private const string Downloads = Repositorio + "/releases/download/";

    public static HttpClient Cliente(HttpMessageHandler? manipulador = null)
    {
        var c = manipulador == null ? new HttpClient() : new HttpClient(manipulador);
        c.DefaultRequestHeaders.UserAgent.ParseAdd("Folga"); // o GitHub recusa pedido sem nome
        c.Timeout = TimeSpan.FromMinutes(15);
        return c;
    }

    /// <returns>null quando a versão atual é a mais nova</returns>
    public static async Task<Novidade?> Procurar(HttpClient cliente, Version atual, CancellationToken ct = default) =>
        Interpretar(await cliente.GetStringAsync(Ultima, ct), atual);

    public static Novidade? Interpretar(string json, Version atual)
    {
        using var doc = JsonDocument.Parse(json);
        var raiz = doc.RootElement;
        string tag = raiz.GetProperty("tag_name").GetString() ?? "";
        var m = Regex.Match(tag, @"^v?(\d+\.\d+\.\d+)$");
        if (!m.Success) return null;
        var versao = Version.Parse(m.Groups[1].Value);
        if (versao <= atual) return null;

        string? Arquivo(string nome) => raiz.GetProperty("assets").EnumerateArray()
            .Where(a => a.GetProperty("name").GetString() == nome)
            .Select(a => a.GetProperty("browser_download_url").GetString())
            .FirstOrDefault(u => u != null && u.StartsWith(Downloads, StringComparison.Ordinal));

        return new Novidade(versao, $"{Repositorio}/releases/tag/{tag}",
                            Arquivo($"Folga-{versao}-instalador.exe"), Arquivo($"Folga-{versao}-portatil.exe"),
                            Arquivo("SHA256SUMS.txt"));
    }

    /// <summary>Linha no formato "hash  nome", como o publicar.ps1 gera.</summary>
    public static string? HashEsperado(string somas, string nome) =>
        somas.Split('\n').Select(l => l.Trim().Split(' ', 2, StringSplitOptions.RemoveEmptyEntries))
             .Where(p => p.Length == 2 && p[1].Trim() == nome && Regex.IsMatch(p[0], "^[0-9a-fA-F]{64}$"))
             .Select(p => p[0]).FirstOrDefault();

    /// <summary>Baixa para <paramref name="destino"/>. Se não conferir com o hash, apaga e lança erro.</summary>
    public static async Task Baixar(HttpClient cliente, string url, string urlSomas, string destino, CancellationToken ct = default)
    {
        string nome = url[(url.LastIndexOf('/') + 1)..];
        string esperado = HashEsperado(await cliente.GetStringAsync(urlSomas, ct), nome)
                          ?? throw new InvalidDataException($"A release não informa o SHA256 de {nome}.");
        bool confere = false;
        try
        {
            using (var resposta = await cliente.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct))
            {
                resposta.EnsureSuccessStatusCode();
                await using var arquivo = new FileStream(destino, FileMode.Create, FileAccess.Write, FileShare.None);
                await resposta.Content.CopyToAsync(arquivo, ct);
            }
            await using (var baixado = File.OpenRead(destino))
                confere = Convert.ToHexString(await SHA256.HashDataAsync(baixado, ct))
                                 .Equals(esperado, StringComparison.OrdinalIgnoreCase);
            if (!confere) throw new InvalidDataException("O arquivo baixado não confere com o da release.");
        }
        finally { if (!confere && File.Exists(destino)) File.Delete(destino); }
    }

    /// <summary>
    /// Põe <paramref name="novo"/> no lugar do programa, que pode estar rodando: o Windows deixa renomear.
    /// O antigo fica em "*.antigo" até a próxima abertura.
    /// </summary>
    public static void Trocar(string exe, string novo)
    {
        string antigo = exe + ".antigo";
        File.Move(exe, antigo, overwrite: true);
        try { File.Move(novo, exe); }
        catch { File.Move(antigo, exe); throw; }
    }
}

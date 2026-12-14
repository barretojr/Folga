using System.Net;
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
    private const string Releases = "https://api.github.com/repos/barretojr/Folga/releases?per_page=20";
    private const string Downloads = Repositorio + "/releases/download/";

    public static HttpClient Cliente(HttpMessageHandler? manipulador = null)
    {
        var c = manipulador == null ? new HttpClient() : new HttpClient(manipulador);
        c.DefaultRequestHeaders.UserAgent.ParseAdd("Folga"); // o GitHub recusa pedido sem nome
        c.Timeout = TimeSpan.FromMinutes(15);
        return c;
    }

    /// <returns>null quando a versão atual é a mais nova</returns>
    public static async Task<Novidade?> Procurar(HttpClient cliente, Version atual, bool testes = false, CancellationToken ct = default) =>
        Interpretar(await cliente.GetStringAsync(Releases, ct), atual, testes);

    /// <summary>De quanto em quanto tempo o app aberto pergunta se há versão nova.</summary>
    public static readonly TimeSpan Entre = TimeSpan.FromMinutes(15);

    /// <summary>
    /// O servidor desativou a versão <paramref name="atual"/>. Só vale se já há para onde ir: sem isso, um número errado
    /// no painel travaria todo mundo sem saída.
    /// </summary>
    public static bool Obrigatoria(Version atual, Version? minima, Version? disponivel) =>
        minima != null && atual < minima && disponivel >= minima;

    /// <summary>Instalar sozinho a mesma versão de novo só depois de um tempo: nem laço, nem desistir para sempre.</summary>
    public static bool PodeTentar(string tentada, DateTime? quando, Version versao, DateTime agora, bool obrigatoria) =>
        tentada != versao.ToString() || HoraDeProcurar(quando, agora, TimeSpan.FromHours(obrigatoria ? 1 : 24));

    public static bool HoraDeProcurar(DateTime? ultima, DateTime agora, TimeSpan intervalo) =>
        ultima is not { } quando || agora - quando >= intervalo || agora < quando;

    public sealed class Consulta
    {
        private string? _marca, _json;

        /// <param name="teto">versão liberada pelo servidor do projeto; nada acima dela é oferecido</param>
        public async Task<Novidade?> Procurar(HttpClient cliente, Version atual, bool testes = false, CancellationToken ct = default, Version? teto = null)
        {
            using var pedido = new HttpRequestMessage(HttpMethod.Get, Releases);
            if (_marca != null && _json != null) pedido.Headers.TryAddWithoutValidation("If-None-Match", _marca);
            using var resposta = await cliente.SendAsync(pedido, ct);
            if (resposta.StatusCode != HttpStatusCode.NotModified || _json == null)
            {
                resposta.EnsureSuccessStatusCode();
                _json = await resposta.Content.ReadAsStringAsync(ct);
                _marca = resposta.Headers.ETag?.ToString();
            }
            return Interpretar(_json, atual, testes, teto);
        }
    }

    public static Novidade? Interpretar(string json, Version atual, bool testes = false, Version? teto = null)
    {
        using var doc = JsonDocument.Parse(json);
        var raiz = doc.RootElement;
        if (raiz.ValueKind != JsonValueKind.Array)
            return InterpretarItem(raiz, atual, testes) is { } unica && (teto == null || unica.Versao <= teto) ? unica : null;

        Novidade? melhor = null;
        foreach (var item in raiz.EnumerateArray())
        {
            var candidata = InterpretarItem(item, atual, testes);
            if (candidata != null && (teto == null || candidata.Versao <= teto) && (melhor == null || candidata.Versao > melhor.Versao))
                melhor = candidata;
        }
        return melhor;
    }

    private static Novidade? InterpretarItem(JsonElement raiz, Version atual, bool testes)
    {
        if (raiz.ValueKind != JsonValueKind.Object) return null;
        if (raiz.TryGetProperty("draft", out var rascunho) && rascunho.ValueKind == JsonValueKind.True) return null;
        // Antes da 1.0.0 todas as versões são pré-release; a partir da 1.0.0 só avisa de versões finais, a não ser que a pessoa peça as de teste.
        if (!testes && atual.Major >= 1 && raiz.TryGetProperty("prerelease", out var pre) && pre.ValueKind == JsonValueKind.True)
            return null;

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

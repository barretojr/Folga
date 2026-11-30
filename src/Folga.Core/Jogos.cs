// Jogos e launchers da Steam, Epic e Riot, lendo o que cada loja grava neste PC. Só lê.
using System.Net.NetworkInformation;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace Folga.Core;

/// <param name="Abrir">link da loja (steam://…) ou caminho do .exe</param>
public sealed record Jogo(string Loja, string Nome, string Pasta, string? Abrir);

public sealed record Rede(double MediaMs, double VariacaoMs, int PerdaPorcento);

public static class Jogos
{
    private static string DadosDoPrograma => Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);

    private static readonly object Trava = new();
    private static (DateTime Quando, Biblioteca Biblioteca) _recente;

    public static List<Jogo> Listar() => [.. Ler().Jogos];

    /// <summary>A leitura do último minuto, para quem consulta a toda hora.</summary>
    public static Biblioteca Recente()
    {
        lock (Trava)
        {
            if (DateTime.UtcNow - _recente.Quando > TimeSpan.FromMinutes(1)) _recente = (DateTime.UtcNow, Ler());
            return _recente.Biblioteca;
        }
    }

    public static Biblioteca Ler()
    {
        var lojas = new List<Loja>();
        var achados = new List<Jogo>();
        Tentar(() => DaSteam(lojas, achados));
        Tentar(() => DaEpic(lojas, achados));
        Tentar(() => DaRiot(lojas, achados));
        return new Biblioteca(lojas, achados.DistinctBy(j => j.Pasta, StringComparer.OrdinalIgnoreCase)
                                            .OrderBy(j => j.Nome, StringComparer.CurrentCultureIgnoreCase)
                                            .ToList());

        // Uma loja com arquivo estragado não pode esconder as outras.
        static void Tentar(Action ler)
        {
            try { ler(); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or ArgumentException
                                        or System.Security.SecurityException) { }
        }
    }

    /// <summary>Nomes (sem ".exe") dos programas que a instalação do jogo traz.</summary>
    public static IEnumerable<string> Executaveis(Jogo jogo)
    {
        var opcoes = new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 4, IgnoreInaccessible = true };
        try { return Directory.EnumerateFiles(jogo.Pasta, "*.exe", opcoes).Select(e => Path.GetFileNameWithoutExtension(e)).ToList(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return []; }
    }

    // ----- Steam: pastas de biblioteca no libraryfolders.vdf e um appmanifest por jogo -----

    /// <summary>Todos os valores de uma chave num arquivo de texto da Steam ("chave" "valor").</summary>
    public static IEnumerable<string> ValoresVdf(string texto, string chave)
    {
        var padrao = $"\"{Regex.Escape(chave)}\"[\\t ]+\"(?<valor>(?:\\\\.|[^\"\\\\])*)\"";
        foreach (Match m in Regex.Matches(texto, padrao, RegexOptions.IgnoreCase))
            yield return m.Groups["valor"].Value.Replace("\\\\", "\\");
    }

    private static void DaSteam(List<Loja> lojas, List<Jogo> achados)
    {
        using var chave = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam");
        if (chave?.GetValue("SteamPath") is not string instalacao) return;
        instalacao = Path.GetFullPath(instalacao);

        var bibliotecas = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { instalacao };
        string indice = Path.Combine(instalacao, "steamapps", "libraryfolders.vdf");
        if (File.Exists(indice)) bibliotecas.UnionWith(ValoresVdf(File.ReadAllText(indice), "path"));

        lojas.Add(new Loja("Steam", instalacao, bibliotecas.Select(b => Path.Combine(b, "steamapps", "common")).ToList(),
                           Path.Combine(instalacao, "steam.exe"), "-shutdown"));

        foreach (string biblioteca in bibliotecas)
        {
            string steamapps = Path.Combine(biblioteca, "steamapps");
            if (!Directory.Exists(steamapps)) continue;
            foreach (string manifesto in Directory.EnumerateFiles(steamapps, "appmanifest_*.acf"))
                if (DoManifesto(File.ReadAllText(manifesto), steamapps) is { } jogo) achados.Add(jogo);
        }
    }

    private static Jogo? DoManifesto(string texto, string steamapps)
    {
        string? Primeiro(string nome) => ValoresVdf(texto, nome).FirstOrDefault();
        const string redistribuiveis = "228980"; // componentes da Steam, não é jogo

        if (!uint.TryParse(Primeiro("appid"), out uint id) || id.ToString() == redistribuiveis) return null;
        if (Primeiro("name") is not { } nome || Primeiro("installdir") is not { } subpasta) return null;
        string pasta = Path.Combine(steamapps, "common", subpasta);
        return Directory.Exists(pasta) ? new Jogo("Steam", nome, pasta, $"steam://rungameid/{id}") : null;
    }

    // ----- Epic: um arquivo .item (JSON) por jogo; o launcher se registra como dono do próprio tipo de link -----

    /// <summary>O .exe de um comando registrado, como "C:\...\Programa.exe" %1.</summary>
    public static string? ExecutavelDoComando(string comando)
    {
        var m = Regex.Match(comando, "^\\s*(?:\"(?<exe>[^\"]+\\.exe)\"|(?<exe>[^\"]+?\\.exe))", RegexOptions.IgnoreCase);
        return m.Success ? m.Groups["exe"].Value : null;
    }

    private static void DaEpic(List<Loja> lojas, List<Jogo> achados)
    {
        using var chave = Registry.ClassesRoot.OpenSubKey(@"com.epicgames.launcher\shell\open\command");
        string? exe = chave?.GetValue(null) is string comando ? ExecutavelDoComando(comando) : null;
        string manifestos = Path.Combine(DadosDoPrograma, "Epic", "EpicGamesLauncher", "Data", "Manifests");
        if (exe == null && !Directory.Exists(manifestos)) return;
        lojas.Add(new Loja("Epic", exe == null ? null : Path.GetDirectoryName(Path.GetFullPath(exe)), []));
        if (!Directory.Exists(manifestos)) return;

        foreach (string arquivo in Directory.EnumerateFiles(manifestos, "*.item"))
        {
            using var item = JsonDocument.Parse(File.ReadAllText(arquivo));
            string Campo(string nome) =>
                item.RootElement.TryGetProperty(nome, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : "";

            string nome = Campo("DisplayName"), pasta = Campo("InstallLocation"), codigo = Campo("AppName");
            // O código vai dentro de um link: só letras, números, "_" e "-".
            if (nome.Length == 0 || !Directory.Exists(pasta) || !Regex.IsMatch(codigo, "^[A-Za-z0-9_-]+$")) continue;
            achados.Add(new Jogo("Epic", nome, pasta, $"com.epicgames.launcher://apps/{codigo}?action=launch&silent=true"));
        }
    }

    // ----- Riot: o cliente registra onde está e a pasta de cada produto instalado -----

    /// <summary>Caminho de instalação num "product_settings.yaml" do cliente da Riot.</summary>
    public static string? PastaDaRiot(string yaml)
    {
        var m = Regex.Match(yaml, "^product_install_full_path:\\s*\"?([^\"\\r\\n]+)\"?", RegexOptions.Multiline);
        return m.Success ? m.Groups[1].Value.Trim().Replace('/', '\\') : null;
    }

    /// <summary>Os produtos instalados, um por subpasta "produto.live" dos metadados. O nome é o da pasta do jogo.</summary>
    public static List<Jogo> DaRiot(string metadados, string? cliente)
    {
        var jogos = new List<Jogo>();
        if (!Directory.Exists(metadados)) return jogos;
        foreach (string produto in Directory.EnumerateDirectories(metadados, "*.live"))
        {
            string registro = Path.Combine(produto, Path.GetFileName(produto) + ".product_settings.yaml");
            if (!File.Exists(registro) || PastaDaRiot(File.ReadAllText(registro)) is not { } pasta) continue;
            pasta = Path.TrimEndingDirectorySeparator(pasta);
            // Alguns produtos registram a subpasta "live".
            if (Path.GetFileName(pasta).Equals("live", StringComparison.OrdinalIgnoreCase) && Path.GetDirectoryName(pasta) is { } acima)
                pasta = acima;
            string nome = Path.GetFileName(pasta);
            if (nome.Length == 0 || !Directory.Exists(pasta) || (cliente != null && Protecao.Dentro(cliente, pasta))) continue;
            jogos.Add(new Jogo("Riot", nome, pasta, cliente));
        }
        return jogos;
    }

    private static void DaRiot(List<Loja> lojas, List<Jogo> achados)
    {
        string raiz = Path.Combine(DadosDoPrograma, "Riot Games");
        string? cliente = null;
        string instalacoes = Path.Combine(raiz, "RiotClientInstalls.json");
        if (File.Exists(instalacoes))
        {
            using var json = JsonDocument.Parse(File.ReadAllText(instalacoes));
            if (json.RootElement.TryGetProperty("rc_default", out var v) && v.ValueKind == JsonValueKind.String &&
                File.Exists(v.GetString()))
                cliente = Path.GetFullPath(v.GetString()!);
        }
        var jogos = DaRiot(Path.Combine(raiz, "Metadata"), cliente);
        // Sem o registro da instalação, o cliente costuma estar ao lado da pasta dos jogos.
        cliente ??= jogos.Select(j => Path.Combine(Path.GetDirectoryName(j.Pasta) ?? j.Pasta, "Riot Client", "RiotClientServices.exe"))
                         .FirstOrDefault(File.Exists);
        jogos = jogos.Select(j => j with { Abrir = cliente }).ToList();
        if (cliente == null && jogos.Count == 0) return;
        lojas.Add(new Loja("Riot", cliente == null ? null : Path.GetDirectoryName(cliente), []));
        achados.AddRange(jogos);
    }

    // ----- rede -----

    /// <summary>10 pings: média, variação entre um e o seguinte e quantos se perderam.</summary>
    public static async Task<Rede> TestarRede(string destino = "1.1.1.1")
    {
        const int tentativas = 10;
        var respostas = new List<double>(tentativas);
        using (var ping = new Ping())
            for (int i = 0; i < tentativas; i++, await Task.Delay(150))
            {
                try
                {
                    if (await ping.SendPingAsync(destino, 1500) is { Status: IPStatus.Success } r) respostas.Add(r.RoundtripTime);
                }
                catch (PingException) { } // conta como perdido
            }

        if (respostas.Count == 0) return new Rede(0, 0, 100);
        double variacao = respostas.Zip(respostas.Skip(1), (a, b) => Math.Abs(b - a)).DefaultIfEmpty(0).Average();
        return new Rede(respostas.Average(), variacao, (tentativas - respostas.Count) * 100 / tentativas);
    }
}

// Jogos instalados pela Steam, Epic e Riot, lendo os arquivos que cada loja grava. Só lê.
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

    public static List<Jogo> Listar()
    {
        var achados = new List<Jogo>();
        Tentar(() => achados.AddRange(DaSteam()));
        Tentar(() => achados.AddRange(DaEpic()));
        Tentar(() => achados.AddRange(DaRiot()));
        return achados.DistinctBy(j => j.Pasta, StringComparer.OrdinalIgnoreCase)
                      .OrderBy(j => j.Nome, StringComparer.CurrentCultureIgnoreCase)
                      .ToList();

        // Uma loja com arquivo estragado não pode esconder as outras.
        static void Tentar(Action ler)
        {
            try { ler(); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or ArgumentException) { }
        }
    }

    // ----- Steam: pastas de biblioteca no libraryfolders.vdf e um appmanifest por jogo -----

    /// <summary>Todos os valores de uma chave num arquivo de texto da Steam ("chave" "valor").</summary>
    public static IEnumerable<string> ValoresVdf(string texto, string chave)
    {
        var padrao = $"\"{Regex.Escape(chave)}\"[\\t ]+\"(?<valor>(?:\\\\.|[^\"\\\\])*)\"";
        foreach (Match m in Regex.Matches(texto, padrao, RegexOptions.IgnoreCase))
            yield return m.Groups["valor"].Value.Replace("\\\\", "\\");
    }

    private static IEnumerable<Jogo> DaSteam()
    {
        using var chave = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam");
        if (chave?.GetValue("SteamPath") is not string instalacao) yield break;
        instalacao = Path.GetFullPath(instalacao);

        var bibliotecas = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { instalacao };
        string indice = Path.Combine(instalacao, "steamapps", "libraryfolders.vdf");
        if (File.Exists(indice)) bibliotecas.UnionWith(ValoresVdf(File.ReadAllText(indice), "path"));

        foreach (string biblioteca in bibliotecas)
        {
            string steamapps = Path.Combine(biblioteca, "steamapps");
            if (!Directory.Exists(steamapps)) continue;
            foreach (string manifesto in Directory.EnumerateFiles(steamapps, "appmanifest_*.acf"))
                if (DoManifesto(File.ReadAllText(manifesto), steamapps) is { } jogo) yield return jogo;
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

    // ----- Epic: um arquivo .item (JSON) por jogo -----

    private static IEnumerable<Jogo> DaEpic()
    {
        string manifestos = Path.Combine(DadosDoPrograma, "Epic", "EpicGamesLauncher", "Data", "Manifests");
        if (!Directory.Exists(manifestos)) yield break;

        foreach (string arquivo in Directory.EnumerateFiles(manifestos, "*.item"))
        {
            using var item = JsonDocument.Parse(File.ReadAllText(arquivo));
            string Campo(string nome) =>
                item.RootElement.TryGetProperty(nome, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : "";

            string nome = Campo("DisplayName"), pasta = Campo("InstallLocation"), codigo = Campo("AppName");
            // O código vai dentro de um link: só letras, números, "_" e "-".
            if (nome.Length == 0 || !Directory.Exists(pasta) || !Regex.IsMatch(codigo, "^[A-Za-z0-9_-]+$")) continue;
            yield return new Jogo("Epic", nome, pasta, $"com.epicgames.launcher://apps/{codigo}?action=launch&silent=true");
        }
    }

    // ----- Riot: o cliente registra a pasta de cada produto; como reserva, a pasta padrão em cada disco -----

    private static readonly (string Produto, string Nome)[] ProdutosDaRiot =
        [("valorant.live", "VALORANT"), ("league_of_legends.live", "League of Legends")];

    /// <summary>Caminho de instalação num "product_settings.yaml" do cliente da Riot.</summary>
    public static string? PastaDaRiot(string yaml)
    {
        var m = Regex.Match(yaml, "^product_install_full_path:\\s*\"?([^\"\\r\\n]+)\"?", RegexOptions.Multiline);
        return m.Success ? m.Groups[1].Value.Trim().Replace('/', '\\') : null;
    }

    private static IEnumerable<Jogo> DaRiot()
    {
        var discos = DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed && d.IsReady).Select(d => d.Name).ToList();
        foreach (var (produto, nome) in ProdutosDaRiot)
        {
            var candidatas = new List<string>();
            string registro = Path.Combine(DadosDoPrograma, "Riot Games", "Metadata", produto, produto + ".product_settings.yaml");
            if (File.Exists(registro) && PastaDaRiot(File.ReadAllText(registro)) is { } registrada)
                // O VALORANT registra a subpasta "live".
                candidatas.Add(Path.GetFileName(registrada).Equals("live", StringComparison.OrdinalIgnoreCase)
                    ? Path.GetDirectoryName(registrada)! : registrada);
            candidatas.AddRange(discos.Select(d => Path.Combine(d, "Riot Games", nome)));

            if (candidatas.FirstOrDefault(Directory.Exists) is not { } pasta) continue;
            string cliente = Path.Combine(Path.GetDirectoryName(pasta) ?? pasta, "Riot Client", "RiotClientServices.exe");
            yield return new Jogo("Riot", nome, pasta, File.Exists(cliente) ? cliente : null);
        }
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

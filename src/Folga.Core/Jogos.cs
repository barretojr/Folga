// Detecção de jogos baseada em GameLibrary.cs do ResetExplode (MIT, © Gustavo). Só lê arquivos e registro.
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
    public static List<Jogo> Listar()
    {
        var lista = new List<Jogo>();
        foreach (var fonte in new Func<IEnumerable<Jogo>>[] { Steam, Epic, Riot })
        {
            try { lista.AddRange(fonte()); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { }
        }
        return lista.DistinctBy(j => j.Pasta, StringComparer.OrdinalIgnoreCase)
                    .DistinctBy(j => j.Loja == "Riot" ? "riot:" + j.Nome : j.Pasta, StringComparer.OrdinalIgnoreCase)
                    .OrderBy(j => j.Nome, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    /// <summary>Valor de uma chave num arquivo VDF/ACF da Steam.</summary>
    public static IEnumerable<string> ValoresVdf(string texto, string chave) =>
        Regex.Matches(texto, "\"" + Regex.Escape(chave) + "\"\\s+\"((?:[^\"\\\\]|\\\\.)*)\"", RegexOptions.IgnoreCase)
             .Select(m => m.Groups[1].Value.Replace(@"\\", @"\"));

    private static IEnumerable<Jogo> Steam()
    {
        if (Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam")?.GetValue("SteamPath") is not string raiz) yield break;
        raiz = Path.GetFullPath(raiz);
        var bibliotecas = new List<string> { raiz };
        string indice = Path.Combine(raiz, "steamapps", "libraryfolders.vdf");
        if (File.Exists(indice)) bibliotecas.AddRange(ValoresVdf(File.ReadAllText(indice), "path"));

        foreach (var apps in bibliotecas.Select(b => Path.Combine(b, "steamapps")).Distinct(StringComparer.OrdinalIgnoreCase).Where(Directory.Exists))
            foreach (var arquivo in Directory.EnumerateFiles(apps, "appmanifest_*.acf"))
            {
                string t = File.ReadAllText(arquivo);
                string? id = ValoresVdf(t, "appid").FirstOrDefault(), nome = ValoresVdf(t, "name").FirstOrDefault(),
                        pasta = ValoresVdf(t, "installdir").FirstOrDefault();
                if (id == null || nome == null || pasta == null || !id.All(char.IsDigit) || id == "228980") continue;
                string completa = Path.Combine(apps, "common", pasta);
                if (Directory.Exists(completa)) yield return new Jogo("Steam", nome, completa, $"steam://rungameid/{id}");
            }
    }

    private static IEnumerable<Jogo> Epic()
    {
        string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                                  "Epic", "EpicGamesLauncher", "Data", "Manifests");
        if (!Directory.Exists(dir)) yield break;
        foreach (var f in Directory.EnumerateFiles(dir, "*.item"))
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(f));
            string? Texto(string k) => doc.RootElement.TryGetProperty(k, out var v) ? v.GetString() : null;
            string? nome = Texto("DisplayName"), pasta = Texto("InstallLocation"), app = Texto("AppName");
            if (nome == null || pasta == null || app == null || !Directory.Exists(pasta) || !Regex.IsMatch(app, @"^[\w-]+$")) continue;
            yield return new Jogo("Epic", nome, pasta, $"com.epicgames.launcher://apps/{app}?action=launch&silent=true");
        }
    }

    /// <summary>Caminho de instalação num "product_settings.yaml" do cliente da Riot.</summary>
    public static string? PastaDaRiot(string yaml)
    {
        var m = Regex.Match(yaml, "^product_install_full_path:\\s*\"?([^\"\\r\\n]+)\"?", RegexOptions.Multiline);
        return m.Success ? m.Groups[1].Value.Trim().Replace('/', '\\') : null;
    }

    private static IEnumerable<Jogo> Riot()
    {
        // Primeiro o que o cliente da Riot registrou, que vale para instalação em qualquer pasta.
        string metadados = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Riot Games");
        foreach (var (produto, nome) in new[] { ("valorant.live", "VALORANT"), ("league_of_legends.live", "League of Legends") })
        {
            string yaml = Path.Combine(metadados, "Metadata", produto, produto + ".product_settings.yaml");
            if (!File.Exists(yaml) || PastaDaRiot(File.ReadAllText(yaml)) is not { } pasta) continue;
            // O VALORANT registra a subpasta "live".
            if (Path.GetFileName(pasta).Equals("live", StringComparison.OrdinalIgnoreCase)) pasta = Path.GetDirectoryName(pasta)!;
            if (!Directory.Exists(pasta)) continue;
            string cliente = Path.Combine(Path.GetDirectoryName(pasta) ?? "", "Riot Client", "RiotClientServices.exe");
            yield return new Jogo("Riot", nome, pasta, File.Exists(cliente) ? cliente : null);
        }

        foreach (var (pasta, nome) in new[] { ("VALORANT", "VALORANT"), ("League of Legends", "League of Legends") })
            foreach (var disco in DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed && d.IsReady))
            {
                string caminho = Path.Combine(disco.Name, "Riot Games", pasta);
                if (!Directory.Exists(caminho)) continue;
                string cliente = Path.Combine(disco.Name, "Riot Games", "Riot Client", "RiotClientServices.exe");
                yield return new Jogo("Riot", nome, caminho, File.Exists(cliente) ? cliente : null);
            }
    }

    /// <summary>10 pings: média, variação e perda.</summary>
    public static async Task<Rede> TestarRede(string destino = "1.1.1.1")
    {
        using var ping = new Ping();
        var tempos = new List<double>();
        for (int i = 0; i < 10; i++)
        {
            try
            {
                var r = await ping.SendPingAsync(destino, 1500);
                if (r.Status == IPStatus.Success) tempos.Add(r.RoundtripTime);
            }
            catch (PingException) { }
            await Task.Delay(150);
        }
        if (tempos.Count == 0) return new Rede(0, 0, 100);
        double variacao = tempos.Count < 2 ? 0 : tempos.Skip(1).Select((t, i) => Math.Abs(t - tempos[i])).Average();
        return new Rede(tempos.Average(), variacao, (10 - tempos.Count) * 10);
    }
}

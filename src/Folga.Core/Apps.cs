// A lista de processos protegidos parte da do ResetExplode (MIT, © Gustavo). Veja CREDITOS.md.
using System.Diagnostics;

namespace Folga.Core;

/// <summary>App que o Folga conhece pelo nome: junta vários processos e sabe quando não fechar.</summary>
public sealed record AppConhecido(
    string Chave,
    string Nome,
    string[] Processos,
    bool SegundoPlano = false,          // fica escondido na bandeja: no grupo, pode ser encerrado à força
    string[]? Jogos = null,             // se algum destes estiver aberto, não fecha
    bool BloqueiaComJogoSteam = false); // não fecha com jogo da Steam rodando

public static class Catalogo
{
    public static readonly AppConhecido[] Apps =
    [
        new("steam", "Steam", ["steam", "steamwebhelper", "GameOverlayUI"], SegundoPlano: true, BloqueiaComJogoSteam: true),
        new("riot", "Riot Client",
            ["RiotClientServices", "Riot Client", "RiotClientUx", "RiotClientUxRender", "RiotClientCrashHandler"],
            SegundoPlano: true,
            Jogos: ["VALORANT-Win64-Shipping", "VALORANT", "League of Legends", "LeagueClient", "LeagueClientUx", "LoR"]),
        new("blitz", "Blitz", ["Blitz"], SegundoPlano: true),
        new("nvidia-overlay", "NVIDIA Overlay", ["NVIDIA Overlay"], SegundoPlano: true),
        new("amd-software", "AMD Software (painel e overlay)", ["RadeonSoftware", "AMDRSServ"], SegundoPlano: true),
        new("epic", "Epic Games Launcher", ["EpicGamesLauncher", "EpicWebHelper"], SegundoPlano: true),
        new("onedrive", "OneDrive", ["OneDrive"], SegundoPlano: true),
        new("discord", "Discord", ["Discord"]),
        new("brave", "Brave", ["brave"]),
        new("chrome", "Google Chrome", ["chrome"]),
        new("edge", "Microsoft Edge", ["msedge"]),
        new("firefox", "Firefox", ["firefox"]),
        new("opera", "Opera / Opera GX", ["opera"]),
        new("vscode", "VS Code", ["Code"]),
        new("teams", "Microsoft Teams", ["ms-teams", "Teams"]),
        new("spotify", "Spotify", ["Spotify"]),
    ];

    /// <summary>Grupo "fechar de uma vez" sugerido na primeira abertura.</summary>
    public static readonly string[] GrupoPadrao = ["steam", "riot", "blitz", "nvidia-overlay"];

    /// <summary>Sistema, segurança, drivers e anti-cheat: nunca aparecem na lista nem podem ser fechados.</summary>
    public static readonly HashSet<string> Protegidos = new(StringComparer.OrdinalIgnoreCase)
    {
        "System", "Idle", "Registry", "Memory Compression", "Secure System", "smss", "csrss", "wininit", "winlogon",
        "services", "lsass", "LsaIso", "svchost", "dwm", "explorer", "fontdrvhost", "sihost", "ctfmon", "taskhostw",
        "RuntimeBroker", "StartMenuExperienceHost", "ShellExperienceHost", "ShellHost", "SearchHost", "SearchIndexer",
        "TextInputHost", "SecurityHealthService", "SecurityHealthSystray", "MsMpEng", "NisSrv", "MpDefenderCoreService",
        "SgrmBroker", "audiodg", "conhost", "dllhost", "spoolsv", "WmiPrvSE", "LockApp", "ApplicationFrameHost",
        "SystemSettings", "smartscreen", "WUDFHost", "dasHost", "nvcontainer", "NVDisplay.Container", "atiesrxx",
        "atieclxx", "vgc", "vgtray", "UserOOBEBroker", "backgroundTaskHost", "Folga",
    };

    public static AppConhecido? PorProcesso(string nome) =>
        Apps.FirstOrDefault(a => a.Processos.Contains(nome, StringComparer.OrdinalIgnoreCase));
}

/// <summary>Um app aberto, com todos os seus processos somados.</summary>
public sealed class AppAberto
{
    public required string Chave { get; init; }
    public required string Nome { get; init; }
    public AppConhecido? Conhecido { get; init; }
    public List<Processo> Processos { get; } = [];
    public long Privada => Processos.Sum(p => p.Privada);
    public long Reservada => Processos.Sum(p => p.Reservada);
}

public sealed record Agrupamento(List<AppAberto> Apps, long SistemaPrivada);

public static class Agrupador
{
    private const string WebView = "msedgewebview2";
    private static readonly Dictionary<string, string> Descricoes = new(StringComparer.OrdinalIgnoreCase);

    public static Agrupamento Agrupar() =>
        Agrupar(Processos.Listar(), Process.GetCurrentProcess().SessionId, Environment.ProcessId, Descrever);

    public static Agrupamento Agrupar(IReadOnlyList<Processo> processos, int sessao, int proprio, Func<Processo, string?> descrever)
    {
        var porId = processos.GroupBy(p => p.Id).ToDictionary(g => g.Key, g => g.First());
        var grupos = new Dictionary<string, AppAberto>(StringComparer.OrdinalIgnoreCase);
        long sistema = 0;

        bool Oculto(Processo p) => p.Sessao != sessao || p.Id == proprio || Catalogo.Protegidos.Contains(p.Nome);

        foreach (var p in processos)
        {
            if (p.Id == 0) continue;
            // As janelas WebView2 entram na conta do app que as abriu.
            var dono = p.Nome.Equals(WebView, StringComparison.OrdinalIgnoreCase) ? Dono(p, porId) : p;
            if (Oculto(p) || Oculto(dono)) { sistema += p.Privada; continue; }

            var conhecido = Catalogo.PorProcesso(dono.Nome);
            string chave = conhecido?.Chave ?? dono.Nome.ToLowerInvariant();
            if (!grupos.TryGetValue(chave, out var app))
                grupos[chave] = app = new AppAberto
                {
                    Chave = chave,
                    Conhecido = conhecido,
                    Nome = conhecido?.Nome ?? (descrever(dono) is { Length: > 0 } d ? d : dono.Nome),
                };
            app.Processos.Add(p);
        }
        return new Agrupamento(grupos.Values.OrderByDescending(a => a.Privada).ToList(), sistema);
    }

    /// <summary>Sobe a árvore até o primeiro ancestral que não é WebView2 (e que nasceu antes do filho).</summary>
    private static Processo Dono(Processo p, Dictionary<int, Processo> porId)
    {
        var atual = p;
        for (int i = 0; i < 16; i++)
        {
            if (!porId.TryGetValue(atual.IdPai, out var pai) || pai.CriadoEm > atual.CriadoEm || pai.Id == atual.Id) return p;
            if (!pai.Nome.Equals(WebView, StringComparison.OrdinalIgnoreCase)) return pai;
            atual = pai;
        }
        return p;
    }

    private static string? Descrever(Processo p)
    {
        string? caminho = Processos.Caminho(p.Id);
        if (caminho == null) return null;
        lock (Descricoes)
        {
            if (!Descricoes.TryGetValue(caminho, out var d))
            {
                try { d = FileVersionInfo.GetVersionInfo(caminho).FileDescription?.Trim() ?? ""; }
                catch { d = ""; }
                Descricoes[caminho] = d;
            }
            return d;
        }
    }
}

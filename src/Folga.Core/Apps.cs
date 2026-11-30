// Quais apps o Folga conhece, o que ele nunca toca e como junta os processos de cada app.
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
    private static AppConhecido Escondido(string chave, string nome, params string[] processos) =>
        new(chave, nome, processos, SegundoPlano: true);

    private static AppConhecido Comum(string chave, string nome, params string[] processos) => new(chave, nome, processos);

    public static readonly AppConhecido[] Apps =
    [
        Escondido("steam", "Steam", "steam", "steamwebhelper", "GameOverlayUI") with { BloqueiaComJogoSteam = true },
        Escondido("riot", "Riot Client", "RiotClientServices", "Riot Client", "RiotClientUx", "RiotClientUxRender", "RiotClientCrashHandler") with
        {
            Jogos = ["VALORANT-Win64-Shipping", "VALORANT", "League of Legends", "LeagueClient", "LeagueClientUx", "LoR"],
        },
        Escondido("blitz", "Blitz", "Blitz"),
        Escondido("nvidia-overlay", "NVIDIA Overlay", "NVIDIA Overlay"),
        Escondido("amd-software", "AMD Software (painel e overlay)", "RadeonSoftware", "AMDRSServ"),
        Escondido("epic", "Epic Games Launcher", "EpicGamesLauncher", "EpicWebHelper"),
        Escondido("onedrive", "OneDrive", "OneDrive"),
        Comum("discord", "Discord", "Discord"),
        Comum("brave", "Brave", "brave"),
        Comum("chrome", "Google Chrome", "chrome"),
        Comum("edge", "Microsoft Edge", "msedge"),
        Comum("firefox", "Firefox", "firefox"),
        Comum("opera", "Opera / Opera GX", "opera"),
        Comum("vscode", "VS Code", "Code"),
        Comum("teams", "Microsoft Teams", "ms-teams", "Teams"),
        Comum("spotify", "Spotify", "Spotify"),
    ];

    /// <summary>Grupo "fechar de uma vez" sugerido na primeira abertura.</summary>
    public static readonly string[] GrupoPadrao = ["steam", "riot", "blitz", "nvidia-overlay"];

    /// <summary>O que nunca aparece na lista nem pode ser fechado, separado por motivo.</summary>
    public static readonly HashSet<string> Protegidos = new(
        new[]
        {
            // Núcleo e sessão do Windows
            "System", "Idle", "Registry", "Memory Compression", "Secure System", "smss", "csrss", "wininit", "winlogon",
            "services", "lsass", "LsaIso", "svchost", "fontdrvhost", "dwm", "conhost", "dllhost", "spoolsv", "WmiPrvSE",
            "WUDFHost", "dasHost", "audiodg",
            // Área de trabalho e telas do próprio Windows
            "explorer", "sihost", "ctfmon", "taskhostw", "RuntimeBroker", "backgroundTaskHost", "ApplicationFrameHost",
            "StartMenuExperienceHost", "ShellExperienceHost", "ShellHost", "SearchHost", "SearchIndexer", "TextInputHost",
            "SystemSettings", "LockApp", "UserOOBEBroker",
            // Segurança
            "SecurityHealthService", "SecurityHealthSystray", "MsMpEng", "NisSrv", "MpDefenderCoreService", "SgrmBroker",
            "smartscreen",
            // Driver de vídeo (NVIDIA e AMD) e anti-cheat da Riot
            "nvcontainer", "NVDisplay.Container", "atiesrxx", "atieclxx", "vgc", "vgtray",
            // O próprio app
            "Folga",
        },
        StringComparer.OrdinalIgnoreCase);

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
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, string> Descricoes = new(StringComparer.OrdinalIgnoreCase);

    public static Agrupamento Agrupar() =>
        Agrupar(Processos.Listar(), Process.GetCurrentProcess().SessionId, Environment.ProcessId, DescricaoDoArquivo);

    /// <summary>
    /// Soma por app o que é do usuário. O que é de outra sessão, protegido ou o próprio Folga vai para o total do sistema.
    /// </summary>
    public static Agrupamento Agrupar(IReadOnlyList<Processo> processos, int sessao, int proprio, Func<Processo, string?> descrever)
    {
        var porId = new Dictionary<int, Processo>();
        foreach (var p in processos) porId.TryAdd(p.Id, p);

        bool DoSistema(Processo p) => p.Sessao != sessao || p.Id == proprio || Catalogo.Protegidos.Contains(p.Nome);

        long sistema = 0;
        var doUsuario = new List<(Processo Processo, Processo Dono)>();
        foreach (var p in processos.Where(p => p.Id != 0))
        {
            var dono = QuemAbriu(p, porId);
            if (DoSistema(p) || DoSistema(dono)) sistema += p.Privada;
            else doUsuario.Add((p, dono));
        }

        var apps = new List<AppAberto>();
        foreach (var grupo in doUsuario.GroupBy(x => Catalogo.PorProcesso(x.Dono.Nome)?.Chave ?? x.Dono.Nome.ToLowerInvariant(),
                                                StringComparer.OrdinalIgnoreCase))
        {
            var dono = grupo.First().Dono;
            var conhecido = Catalogo.PorProcesso(dono.Nome);
            var app = new AppAberto
            {
                Chave = grupo.Key,
                Conhecido = conhecido,
                Nome = conhecido?.Nome ?? (descrever(dono) is { Length: > 0 } descricao ? descricao : dono.Nome),
            };
            app.Processos.AddRange(grupo.Select(x => x.Processo));
            apps.Add(app);
        }
        return new Agrupamento(apps.OrderByDescending(a => a.Privada).ToList(), sistema);
    }

    /// <summary>
    /// A janela de navegador embutida (WebView2) conta no app que a abriu: sobe pelos pais até achar outro programa.
    /// Um "pai" mais novo que o filho é um número de processo reaproveitado, e aí o processo fica sozinho.
    /// </summary>
    private static Processo QuemAbriu(Processo processo, Dictionary<int, Processo> porId)
    {
        static bool Embutido(Processo p) => p.Nome.Equals("msedgewebview2", StringComparison.OrdinalIgnoreCase);
        if (!Embutido(processo)) return processo;

        var visitados = new HashSet<int> { processo.Id };
        var atual = processo;
        while (porId.TryGetValue(atual.IdPai, out var pai) && pai.CriadoEm <= atual.CriadoEm && visitados.Add(pai.Id))
        {
            if (!Embutido(pai)) return pai;
            atual = pai;
        }
        return processo;
    }

    private static string? DescricaoDoArquivo(Processo p) =>
        Processos.Caminho(p.Id) is not { } caminho ? null : Descricoes.GetOrAdd(caminho, c =>
        {
            try { return FileVersionInfo.GetVersionInfo(c).FileDescription?.Trim() ?? ""; }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException) { return ""; }
        });
}

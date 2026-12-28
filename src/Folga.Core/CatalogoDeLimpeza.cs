using static Folga.Core.PastaBase;

namespace Folga.Core;

public sealed record Catalogacao(List<Regra> Regras);

public static class LeitorDeRegras
{
    public const string DownloadsParciais = "system.stale-partial-downloads";

    private const string Sistema = "system", Navegador = "browser", Programa = "application", Desenvolvimento = "development";
    public static readonly string[] ModelosDeIa = [".cache/huggingface/hub", ".ollama/models", ".lmstudio/models"];

    private const string CachesDoChromium = "Cache|Code Cache|GPUCache|DawnGraphiteCache|DawnWebGPUCache";

    public static Catalogacao Embutidas() => new(
    [
        new("system.user-temp", Sistema, "Temporários do seu usuário",
            "Só o que está parado há 7 dias ou mais.")
        {
            Risco = Risco.Seguro, MarcadaPorPadrao = true,
            Raizes = [new(Temp)],
            Filtro = new() { DiasParados = 7 },
        },
        new("system.error-reports", Sistema, "Relatórios de erro do seu usuário",
            "Relatórios que o Windows guardou depois de um programa travar.")
        {
            Risco = Risco.Seguro, MarcadaPorPadrao = true,
            Raizes = [new(Local, "Microsoft/Windows/WER/ReportArchive|ReportQueue")],
            Filtro = new() { DiasParados = 7 },
        },
        new("system.crash-dumps", Sistema, "Despejos de travamento de programas",
            "Servem para investigar por que um programa travou. Depois de apagados não voltam.")
        {
            Raizes = [new(Local, "CrashDumps")],
            Filtro = new() { Nomes = ["*.dmp"] },
        },
        new("system.thumbnails", Sistema, "Miniaturas do Explorador",
            "As miniaturas são geradas de novo quando você abre as pastas.")
        {
            Raizes = [new(Local, "Microsoft/Windows/Explorer")],
            Filtro = new() { Nomes = ["thumbcache_*.db"], NiveisMaximos = 1 },
        },
        new("system.directx-shaders", Sistema, "Cache de shaders do DirectX",
            "Os jogos podem engasgar na primeira vez, enquanto o cache é refeito.")
        {
            Raizes = [new(Local, "D3DSCache")],
        },
        new("system.nvidia-shaders", Sistema, "Cache de shaders da NVIDIA",
            "Os jogos podem engasgar na primeira vez, enquanto o cache é refeito.")
        {
            Raizes = [new(Local, "NVIDIA/DXCache|GLCache")],
        },
        new("system.amd-shaders", Sistema, "Cache de shaders da AMD",
            "Os jogos podem engasgar na primeira vez, enquanto o cache é refeito.")
        {
            Raizes = [new(Local, "AMD/DxCache|DxcCache|GLCache|VkCache")],
        },
        new(DownloadsParciais, Sistema, "Downloads que pararam no meio",
            "Arquivos incompletos na pasta Downloads, parados há 7 dias. Não dá para continuar o download depois.")
        {
            Raizes = [new(Downloads)],
            Filtro = new() { DiasParados = 7, NiveisMaximos = 3, Nomes = ["*.crdownload", "*.part", "*.partial", "*.opdownload"] },
        },

        Chromium("browser.chrome-cache", "Cache do Google Chrome", "Google/Chrome/User Data", "chrome.exe"),
        Chromium("browser.edge-cache", "Cache do Microsoft Edge", "Microsoft/Edge/User Data", "msedge.exe"),
        Chromium("browser.brave-cache", "Cache do Brave", "BraveSoftware/Brave-Browser/User Data", "brave.exe"),
        Chromium("browser.vivaldi-cache", "Cache do Vivaldi", "Vivaldi/User Data", "vivaldi.exe"),
        new("browser.opera-cache", Navegador, "Cache do Opera", "Os sites carregam um pouco mais devagar na primeira visita.")
        {
            Risco = Risco.Seguro, MarcadaPorPadrao = true, Processos = ["opera.exe"],
            Raizes =
            [
                new(Local, $"Opera Software/Opera Stable|Opera GX Stable/{CachesDoChromium}"),
                new(Local, $"Opera Software/Opera Stable|Opera GX Stable/Default/{CachesDoChromium}"),
            ],
        },
        new("browser.firefox-cache", Navegador, "Cache do Firefox", "Os sites carregam um pouco mais devagar na primeira visita.")
        {
            Risco = Risco.Seguro, MarcadaPorPadrao = true, Processos = ["firefox.exe"],
            Raizes = [new(Local, "Mozilla/Firefox/Profiles/*/cache2|startupCache")],
        },

        Electron("application.discord-cache", "Cache do Discord", "discord", "Discord.exe"),
        Electron("application.slack-cache", "Cache do Slack", "Slack", "slack.exe"),
        new("application.vscode-cache", Programa, "Cache do Visual Studio Code", "O editor refaz o cache ao abrir.")
        {
            Risco = Risco.Seguro, MarcadaPorPadrao = true, Processos = ["Code.exe"],
            Raizes = [new(Roaming, $"Code/{CachesDoChromium}|CachedData|CachedExtensionVSIXs")],
        },
        new("application.teams-cache", Programa, "Cache do Microsoft Teams", "O Teams baixa de novo o que precisar.")
        {
            Risco = Risco.Seguro, MarcadaPorPadrao = true, Processos = ["ms-teams.exe"],
            Raizes = [new(Local, $"Packages/MSTeams_8wekyb3d8bbwe/LocalCache/Microsoft/MSTeams/EBWebView/Default|WV2Profile_*/{CachesDoChromium}")],
        },
        new("application.steam-web-cache", Programa, "Cache das páginas da Steam", "A loja e a comunidade carregam do zero uma vez.")
        {
            Risco = Risco.Seguro, MarcadaPorPadrao = true, Processos = ["steam.exe", "steamwebhelper.exe"],
            Raizes =
            [
                new(Local, $"Steam/htmlcache/{CachesDoChromium}"),
                new(Local, $"Steam/htmlcache/Default/{CachesDoChromium}"),
            ],
        },

        Pacotes("development.npm-cache", "Cache do npm", "npm-cache/_cacache", "node.exe"),
        Pacotes("development.yarn-cache", "Cache do Yarn", "Yarn/Cache", "node.exe"),
        Pacotes("development.pip-cache", "Cache do pip", "pip/cache", "python.exe", "pip.exe"),
        Pacotes("development.nuget-http-cache", "Cache de downloads do NuGet", "NuGet/v3-cache|plugins-cache"),
        Pacotes("development.go-build-cache", "Cache de compilação do Go", "go-build", "go.exe"),

        Modelos("ia.huggingface", "Modelos de IA do Hugging Face", ModelosDeIa[0]),
        Modelos("ia.ollama", "Modelos de IA do Ollama", ModelosDeIa[1], "ollama.exe", "ollama app.exe"),
        Modelos("ia.lmstudio", "Modelos de IA do LM Studio", ModelosDeIa[2], "LM Studio.exe"),
    ]);

    private static Regra Modelos(string id, string nome, string caminho, params string[] processos) =>
        new(id, Desenvolvimento, nome, "Precisam ser baixados de novo. Modelo que você criou ou importou não volta.")
        {
            Processos = processos,
            Raizes = [new(Usuario, caminho)],
        };

    private static Regra Chromium(string id, string nome, string dados, string processo) =>
        new(id, Navegador, nome, "Os sites carregam um pouco mais devagar na primeira visita. Senhas e histórico ficam.")
        {
            Risco = Risco.Seguro, MarcadaPorPadrao = true, Processos = [processo],
            Raizes =
            [
                new(Local, $"{dados}/Default|Profile *|Guest Profile/{CachesDoChromium}"),
                new(Local, $"{dados}/ShaderCache|GrShaderCache|GraphiteDawnCache"),
            ],
        };

    private static Regra Electron(string id, string nome, string pasta, string processo) =>
        new(id, Programa, nome, "O programa baixa de novo o que precisar.")
        {
            Risco = Risco.Seguro, MarcadaPorPadrao = true, Processos = [processo],
            Raizes = [new(Roaming, $"{pasta}/{CachesDoChromium}")],
        };

    private static Regra Pacotes(string id, string nome, string caminho, params string[] processos) =>
        new(id, Desenvolvimento, nome, "Os pacotes são baixados ou compilados de novo quando um projeto precisar.")
        {
            Processos = processos,
            Raizes = [new(Local, caminho)],
        };
}

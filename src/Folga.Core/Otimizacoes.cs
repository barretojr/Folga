// Ajustes de jogo adaptados de WindowsTweaks.cs do ResetExplode (MIT, © Gustavo).
// Nada aqui reduz a segurança: Defender, UAC, VBS e Windows Update não são tocados.
using System.Diagnostics;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace Folga.Core;

/// <summary>Um valor do registro: quanto fica com o ajuste ligado.</summary>
public sealed record Valor(string Caminho, string Nome, object Ligado, bool Maquina = false);

public sealed record Otimizacao(string Id, string Grupo, string Titulo, string Descricao, params Valor[] Valores)
{
    public bool PrecisaAdmin => Valores.Any(v => v.Maquina);

    /// <summary>Quando a mudança passa a valer.</summary>
    public Efeito Efeito => Id switch
    {
        "hags" => Efeito.Reiniciar,
        "mouse" or "sem-bing" or "inicio-rapido" => Efeito.SairDaConta,
        _ => Efeito.NaHora,
    };
}

public enum Efeito { NaHora, SairDaConta, Reiniciar }

/// <summary>Aplica e desfaz. O valor que existia antes é guardado na primeira alteração.</summary>
public sealed class Otimizador(string? arquivoDeCopia = null)
{
    private const string PlanoEnergia = "energia";
    private const string AltoDesempenho = "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c";
    private readonly string _arquivo = arquivoDeCopia ?? Path.Combine(Config.Pasta, "otimizacoes.json");

    private const string Cdm = @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager";
    private const string Avancado = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced";

    public static readonly Otimizacao[] Todas =
    [
        new(PlanoEnergia, "Jogos", "Plano de energia: Alto desempenho", "A CPU sobe o clock na hora. Em notebook gasta mais bateria."),
        new("modo-jogo", "Jogos", "Modo de Jogo", "Prioriza o jogo e segura instalações do Windows Update durante a partida.",
            new Valor(@"Software\Microsoft\GameBar", "AutoGameModeEnabled", 1)),
        new("sem-gravacao", "Jogos", "Desligar gravação em segundo plano (Game DVR)", "Libera GPU e disco. Você perde o \"gravar o que aconteceu\" do Xbox Game Bar.",
            new Valor(@"System\GameConfigStore", "GameDVR_Enabled", 0),
            new Valor(@"Software\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled", 0)),
        new("hags", "Jogos", "Agendamento de GPU por hardware", "Necessário para o Frame Generation. Vale depois de reiniciar.",
            new Valor(@"SYSTEM\CurrentControlSet\Control\GraphicsDrivers", "HwSchMode", 2, Maquina: true)),
        new("mouse", "Jogos", "Desligar aceleração do mouse", "Mira consistente. Vale depois de sair e entrar na conta.",
            new Valor(@"Control Panel\Mouse", "MouseSpeed", "0"), new Valor(@"Control Panel\Mouse", "MouseThreshold1", "0"),
            new Valor(@"Control Panel\Mouse", "MouseThreshold2", "0")),

        new("sem-sugestoes", "Menos propaganda", "Desligar sugestões e apps instalados sozinhos", "Tira anúncios do Iniciar e das Configurações.",
            new Valor(Cdm, "SystemPaneSuggestionsEnabled", 0), new Valor(Cdm, "SilentInstalledAppsEnabled", 0),
            new Valor(Cdm, "SubscribedContent-338388Enabled", 0), new Valor(Cdm, "SubscribedContent-338389Enabled", 0),
            new Valor(Cdm, "SubscribedContent-353694Enabled", 0), new Valor(Cdm, "SubscribedContent-353696Enabled", 0)),
        new("sem-id-anuncio", "Menos propaganda", "Desligar ID de publicidade", "Apps deixam de usar um identificador para anúncios.",
            new Valor(@"Software\Microsoft\Windows\CurrentVersion\AdvertisingInfo", "Enabled", 0)),
        new("sem-bing", "Menos propaganda", "Tirar o Bing da busca do Iniciar", "A busca mostra só o que está no PC.",
            new Valor(@"Software\Policies\Microsoft\Windows\Explorer", "DisableSearchBoxSuggestions", 1)),
        new("sem-experiencias", "Menos propaganda", "Desligar \"experiências personalizadas\"", "O Windows não usa seus dados de diagnóstico para sugerir coisas.",
            new Valor(@"Software\Microsoft\Windows\CurrentVersion\Privacy", "TailoredExperiencesWithDiagnosticDataEnabled", 0)),

        new("sem-transparencia", "Leveza", "Desligar transparências", "Um pouco menos de trabalho para a GPU e a memória.",
            new Valor(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "EnableTransparency", 0)),
        new("inicio-rapido", "Leveza", "Sem atraso nos programas de inicialização", "Eles abrem assim que o Windows entra.",
            new Valor(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Serialize", "StartupDelayInMSec", 0)),
        new("sem-widgets", "Leveza", "Esconder o botão de Widgets", "Algumas versões do Windows bloqueiam essa mudança.",
            new Valor(Avancado, "TaskbarDa", 0)),
        new("extensoes", "Leveza", "Mostrar extensões dos arquivos", "Ajuda a perceber um \"foto.jpg.exe\".",
            new Valor(Avancado, "HideFileExt", 0)),
    ];

    private Dictionary<string, string?> Copia() =>
        File.Exists(_arquivo) ? JsonSerializer.Deserialize<Dictionary<string, string?>>(File.ReadAllText(_arquivo)) ?? [] : [];

    private void Guardar(Dictionary<string, string?> copia)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_arquivo)!);
        if (!Config.PodeGravar(_arquivo)) throw new IOException("Não é seguro gravar a cópia dos valores originais.");
        File.WriteAllText(_arquivo, JsonSerializer.Serialize(copia));
    }

    private static RegistryKey Raiz(Valor v) => v.Maquina ? Registry.LocalMachine : Registry.CurrentUser;
    private static string Chave(Otimizacao o, Valor v) => $"{o.Id}|{v.Nome}";

    private static object? Atual(Valor v)
    {
        using var k = Raiz(v).OpenSubKey(v.Caminho);
        return k?.GetValue(v.Nome);
    }

    public bool Ligada(Otimizacao o) =>
        o.Id == PlanoEnergia
            ? PlanoAtivo() == AltoDesempenho
            : o.Valores.All(v => Atual(v)?.ToString() == v.Ligado.ToString());

    public void Aplicar(Otimizacao o)
    {
        var copia = Copia();
        if (o.Id == PlanoEnergia)
        {
            if (!copia.ContainsKey(o.Id)) copia[o.Id] = PlanoAtivo();
            Guardar(copia);
            if (!PowerCfg("/list").Contains(AltoDesempenho, StringComparison.OrdinalIgnoreCase))
                PowerCfg($"-duplicatescheme {AltoDesempenho} {AltoDesempenho}");
            PowerCfg($"/setactive {AltoDesempenho}");
            return;
        }
        foreach (var v in o.Valores)
            if (!copia.ContainsKey(Chave(o, v))) copia[Chave(o, v)] = Atual(v)?.ToString();
        Guardar(copia); // a cópia vem antes da mudança
        foreach (var v in o.Valores) Gravar(v, v.Ligado);
    }

    /// <summary>Volta ao que era antes. Sem cópia (já estava assim antes do Folga), não mexe.</summary>
    public bool Desfazer(Otimizacao o)
    {
        var copia = Copia();
        if (o.Id == PlanoEnergia)
        {
            if (!copia.TryGetValue(o.Id, out var plano) || !Guid.TryParse(plano, out var guid)) return false;
            PowerCfg($"/setactive {guid}");
            copia.Remove(o.Id);
            Guardar(copia);
            return true;
        }
        bool mexeu = false;
        foreach (var v in o.Valores)
        {
            if (!copia.TryGetValue(Chave(o, v), out var antes)) continue;
            if (antes == null)
            {
                using var k = Raiz(v).OpenSubKey(v.Caminho, writable: true);
                k?.DeleteValue(v.Nome, throwOnMissingValue: false);
            }
            else Gravar(v, v.Ligado is int ? int.Parse(antes) : antes);
            copia.Remove(Chave(o, v));
            mexeu = true;
        }
        Guardar(copia);
        return mexeu;
    }

    private static void Gravar(Valor v, object valor)
    {
        using var k = Raiz(v).CreateSubKey(v.Caminho);
        k.SetValue(v.Nome, valor, valor is int ? RegistryValueKind.DWord : RegistryValueKind.String);
    }

    private static string? PlanoAtivo()
    {
        var m = Regex.Match(PowerCfg("/getactivescheme"), @"[0-9a-fA-F\-]{36}");
        return m.Success ? m.Value.ToLowerInvariant() : null;
    }

    private static string PowerCfg(string args) => Comando.Rodar(Path.Combine(Environment.SystemDirectory, "powercfg.exe"), args).Saida;
}

internal static class Comando
{
    public static (int Codigo, string Saida) Rodar(string exe, string args)
    {
        using var p = Process.Start(new ProcessStartInfo(exe, args)
        { RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true })!;
        string saida = p.StandardOutput.ReadToEnd();
        if (!p.WaitForExit(120_000)) return (-1, saida);
        return (p.ExitCode, saida);
    }
}

public sealed record AppDeFabrica(string Pacote, string Nome);

/// <summary>Debloat: só apps desta lista, só para o usuário atual. Todos podem voltar pela Microsoft Store.</summary>
public static class Debloat
{
    public static readonly AppDeFabrica[] Candidatos =
    [
        new("Clipchamp.Clipchamp", "Clipchamp"), new("Microsoft.BingNews", "Notícias"), new("Microsoft.BingWeather", "Clima"),
        new("Microsoft.BingSearch", "Pesquisa Bing"), new("Microsoft.GetHelp", "Obter Ajuda"), new("Microsoft.Getstarted", "Dicas"),
        new("Microsoft.MicrosoftOfficeHub", "Hub do Office"), new("Microsoft.MicrosoftSolitaireCollection", "Paciência"),
        new("Microsoft.People", "Pessoas"), new("Microsoft.PowerAutomateDesktop", "Power Automate"), new("Microsoft.Todos", "To Do"),
        new("Microsoft.WindowsFeedbackHub", "Hub de Comentários"), new("Microsoft.WindowsMaps", "Mapas"),
        new("Microsoft.ZuneVideo", "Filmes e TV"), new("Microsoft.YourPhone", "Vincular ao Celular"),
        new("Microsoft.OutlookForWindows", "Outlook (novo)"), new("Microsoft.Copilot", "Copilot"),
        new("MicrosoftCorporationII.QuickAssist", "Assistência Rápida"), new("MSTeams", "Microsoft Teams"),
        new("Microsoft.SkypeApp", "Skype"), new("Microsoft.MixedReality.Portal", "Realidade Misturada"),
        new("Microsoft.Microsoft3DViewer", "Visualizador 3D"),
    ];

    private static string PowerShell => Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe");

    public static List<AppDeFabrica> Instalados()
    {
        var (_, saida) = Comando.Rodar(PowerShell, "-NoProfile -NonInteractive -Command \"Get-AppxPackage | ForEach-Object Name\"");
        var nomes = saida.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                         .ToHashSet(StringComparer.OrdinalIgnoreCase);
        return Candidatos.Where(c => nomes.Contains(c.Pacote)).ToList();
    }

    public static bool Remover(AppDeFabrica app)
    {
        if (!Candidatos.Contains(app)) return false;
        var (codigo, _) = Comando.Rodar(PowerShell,
            $"-NoProfile -NonInteractive -Command \"$ErrorActionPreference='Stop'; Get-AppxPackage -Name '{app.Pacote}' | Remove-AppxPackage\"");
        return codigo == 0;
    }
}

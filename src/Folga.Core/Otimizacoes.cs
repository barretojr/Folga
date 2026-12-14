// Ajustes do Windows que dá para desfazer, e a remoção de apps de fábrica.
// Nada aqui reduz a segurança: Defender, UAC, VBS e Windows Update não são tocados.
using System.Diagnostics;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace Folga.Core;

/// <summary>Um valor do registro e quanto ele fica com o ajuste ligado.</summary>
public sealed record Valor(string Caminho, string Nome, object Ligado, bool Maquina = false);

public enum Efeito { NaHora, SairDaConta, Reiniciar }

public sealed record Otimizacao(string Id, string Grupo, string Titulo, string Descricao, params Valor[] Valores)
{
    public bool PrecisaAdmin => Valores.Any(v => v.Maquina);

    /// <summary>Quando a mudança passa a valer.</summary>
    public Efeito Efeito => Id switch
    {
        "hags" or "telemetria" or "compatibilidade" or "sem-recall" or "sem-clique-para-fazer" or "widgets-desligados"
            or "sem-patrocinados" or "sem-enviar-atualizacoes" => Efeito.Reiniciar,
        "mouse" or "sem-bing" or "inicio-rapido" or "sem-copilot" or "sem-chat" => Efeito.SairDaConta,
        _ => Efeito.NaHora,
    };
}

/// <summary>O que a conta precisa para ligar o que veio de outro PC.</summary>
public interface IOtimizador
{
    bool Ligada(Otimizacao o);
    void Aplicar(Otimizacao o);
}

/// <summary>
/// Liga e desliga ajustes. Antes de mudar, guarda num JSON o que existia ("ajuste|nome" → valor, ou nulo se o valor
/// não existia). Só a primeira cópia vale: é a de antes de o Folga mexer.
/// </summary>
public sealed class Otimizador(string? arquivoDeCopia = null) : IOtimizador
{
    private const string Energia = "energia"; // o único que não é registro: é o plano de energia
    private const string AltoDesempenho = "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c";

    private const string Conteudo = @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager";
    private const string Atual = @"Software\Microsoft\Windows\CurrentVersion";
    private const string Politicas = @"SOFTWARE\Policies\Microsoft\Windows";

    private readonly string _copias = arquivoDeCopia ?? Path.Combine(Config.Pasta, "otimizacoes.json");

    public static readonly Otimizacao[] Todas =
    [
        .. NoGrupo("Jogos",
            (Energia, "Plano de energia: Alto desempenho", "A CPU sobe o clock na hora. Em notebook gasta mais bateria.", []),
            ("modo-jogo", "Modo de Jogo", "Prioriza o jogo e segura instalações do Windows Update durante a partida.",
                [new(@"Software\Microsoft\GameBar", "AutoGameModeEnabled", 1)]),
            ("sem-gravacao", "Desligar gravação em segundo plano (Game DVR)", "Libera GPU e disco. Você perde o \"gravar o que aconteceu\" do Xbox Game Bar.",
                [new(@"System\GameConfigStore", "GameDVR_Enabled", 0), new(Atual + @"\GameDVR", "AppCaptureEnabled", 0)]),
            ("hags", "Agendamento de GPU por hardware", "Necessário para o Frame Generation. Vale depois de reiniciar.",
                [new(@"SYSTEM\CurrentControlSet\Control\GraphicsDrivers", "HwSchMode", 2, Maquina: true)]),
            ("mouse", "Desligar aceleração do mouse", "Mira consistente. Vale depois de sair e entrar na conta.",
                [new(@"Control Panel\Mouse", "MouseSpeed", "0"), new(@"Control Panel\Mouse", "MouseThreshold1", "0"), new(@"Control Panel\Mouse", "MouseThreshold2", "0")])),

        .. NoGrupo("Menos propaganda",
            ("sem-sugestoes", "Desligar sugestões e apps instalados sozinhos", "Tira anúncios do Iniciar e das Configurações.",
                new[] { "SystemPaneSuggestionsEnabled", "SilentInstalledAppsEnabled", "SubscribedContent-338388Enabled",
                        "SubscribedContent-338389Enabled", "SubscribedContent-353694Enabled", "SubscribedContent-353696Enabled" }
                    .Select(n => new Valor(Conteudo, n, 0)).ToArray()),
            ("sem-id-anuncio", "Desligar ID de publicidade", "Apps deixam de usar um identificador para anúncios.",
                [new(Atual + @"\AdvertisingInfo", "Enabled", 0)]),
            ("sem-bing", "Tirar o Bing da busca do Iniciar", "A busca mostra só o que está no PC.",
                [new(@"Software\Policies\Microsoft\Windows\Explorer", "DisableSearchBoxSuggestions", 1)]),
            ("sem-experiencias", "Desligar \"experiências personalizadas\"", "O Windows não usa seus dados de diagnóstico para sugerir coisas.",
                [new(Atual + @"\Privacy", "TailoredExperiencesWithDiagnosticDataEnabled", 0)])),

        .. NoGrupo("Privacidade (o Windows passa a avisar que há configurações gerenciadas)",
            ("telemetria", "Dados de diagnóstico só os obrigatórios", "Envia à Microsoft o mínimo que a sua edição do Windows permite.",
                [new(Politicas + @"\DataCollection", "AllowTelemetry", 1, Maquina: true)]),
            ("compatibilidade", "Desligar a telemetria de compatibilidade", "Para o inventário de programas e o rastreador de aplicativos.",
                [new(Politicas + @"\AppCompat", "AITEnable", 0, Maquina: true), new(Politicas + @"\AppCompat", "DisableInventory", 1, Maquina: true)]),
            ("sem-copilot", "Desligar o Copilot do Windows", "Tira o assistente deste usuário. Versões recentes podem ignorar: aí remova o app abaixo.",
                [new(@"Software\Policies\Microsoft\Windows\WindowsCopilot", "TurnOffWindowsCopilot", 1)]),
            ("sem-recall", "Desligar o Recall", "Impede o Windows de guardar e analisar capturas da tela (PCs Copilot+).",
                [new(Politicas + @"\WindowsAI", "DisableAIDataAnalysis", 1, Maquina: true)]),
            ("sem-clique-para-fazer", "Desligar o Clique para Fazer", "A IA que analisa o que está na tela para sugerir ações.",
                [new(Politicas + @"\WindowsAI", "DisableClickToDo", 1, Maquina: true)])),

        .. NoGrupo("Em segundo plano",
            ("edge-parado", "Não deixar o Edge carregado sem uso", "Desliga o início acelerado e o modo em segundo plano do Edge.",
                [new(@"SOFTWARE\Policies\Microsoft\Edge", "StartupBoostEnabled", 0, Maquina: true), new(@"SOFTWARE\Policies\Microsoft\Edge", "BackgroundModeEnabled", 0, Maquina: true)]),
            ("widgets-desligados", "Desligar os Widgets de vez", "O painel de notícias deixa de carregar em segundo plano.",
                [new(@"SOFTWARE\Policies\Microsoft\Dsh", "AllowNewsAndInterests", 0, Maquina: true)]),
            ("sem-chat", "Tirar o Chat da barra de tarefas", "O botão do Teams pessoal, em versões do Windows 11 que o têm.",
                [new(Atual + @"\Explorer\Advanced", "TaskbarMn", 0)]),
            ("sem-patrocinados", "Não instalar apps patrocinados", "Só as edições Enterprise e Education obedecem por completo.",
                [new(Politicas + @"\CloudContent", "DisableWindowsConsumerFeatures", 1, Maquina: true)]),
            ("sem-enviar-atualizacoes", "Não enviar atualizações para outros PCs", "O Windows para de usar a sua internet para distribuir atualizações. Elas continuam chegando.",
                [new(Politicas + @"\DeliveryOptimization", "DODownloadMode", 0, Maquina: true)])),

        .. NoGrupo("Leveza",
            ("sem-transparencia", "Desligar transparências", "Um pouco menos de trabalho para a GPU e a memória.",
                [new(Atual + @"\Themes\Personalize", "EnableTransparency", 0)]),
            ("inicio-rapido", "Sem atraso nos programas de inicialização", "Eles abrem assim que o Windows entra.",
                [new(Atual + @"\Explorer\Serialize", "StartupDelayInMSec", 0)]),
            ("sem-widgets", "Esconder o botão de Widgets", "Algumas versões do Windows bloqueiam essa mudança.",
                [new(Atual + @"\Explorer\Advanced", "TaskbarDa", 0)]),
            ("extensoes", "Mostrar extensões dos arquivos", "Ajuda a perceber um \"foto.jpg.exe\".",
                [new(Atual + @"\Explorer\Advanced", "HideFileExt", 0)])),
    ];

    private static IEnumerable<Otimizacao> NoGrupo(string grupo, params (string Id, string Titulo, string Descricao, Valor[] Valores)[] itens) =>
        itens.Select(i => new Otimizacao(i.Id, grupo, i.Titulo, i.Descricao, i.Valores));

    public bool Ligada(Otimizacao o) =>
        o.Id == Energia ? PlanoEmUso() == AltoDesempenho : o.Valores.All(v => Ler(v)?.ToString() == v.Ligado.ToString());

    public void Aplicar(Otimizacao o)
    {
        var copias = LerCopias();
        if (o.Id == Energia)
        {
            copias.TryAdd(Energia, PlanoEmUso());
            GravarCopias(copias);
            // Em alguns PCs o plano de alto desempenho está escondido: duplicar o traz de volta.
            if (!PowerCfg("/list").Contains(AltoDesempenho, StringComparison.OrdinalIgnoreCase))
                PowerCfg($"-duplicatescheme {AltoDesempenho} {AltoDesempenho}");
            PowerCfg($"/setactive {AltoDesempenho}");
            return;
        }
        foreach (var v in o.Valores) copias.TryAdd($"{o.Id}|{v.Nome}", Ler(v)?.ToString());
        GravarCopias(copias); // a cópia é gravada antes de qualquer mudança
        foreach (var v in o.Valores) Escrever(v, v.Ligado);
    }

    /// <summary>Volta ao que era. Sem cópia (já estava assim antes do Folga), não mexe e devolve falso.</summary>
    /// <summary>Os ajustes com cópia do valor original: os que o Folga mudou e ainda dá para desfazer.</summary>
    public List<Otimizacao> Guardadas()
    {
        var copias = LerCopias();
        return Todas.Where(o => o.Id == Energia ? copias.ContainsKey(Energia) : o.Valores.Any(v => copias.ContainsKey($"{o.Id}|{v.Nome}"))).ToList();
    }

    public bool Desfazer(Otimizacao o)
    {
        var copias = LerCopias();
        bool mexeu = false;
        if (o.Id == Energia)
        {
            if (!copias.Remove(Energia, out var plano) || !Guid.TryParse(plano, out var guid)) return false;
            PowerCfg($"/setactive {guid}");
            mexeu = true;
        }
        foreach (var v in o.Valores)
        {
            if (!copias.Remove($"{o.Id}|{v.Nome}", out var antes)) continue;
            if (antes != null) Escrever(v, v.Ligado is int ? int.Parse(antes) : antes);
            else
            {
                using var chave = Raiz(v).OpenSubKey(v.Caminho, writable: true);
                chave?.DeleteValue(v.Nome, throwOnMissingValue: false);
            }
            mexeu = true;
        }
        if (mexeu) GravarCopias(copias);
        return mexeu;
    }

    private Dictionary<string, string?> LerCopias() =>
        File.Exists(_copias) ? JsonSerializer.Deserialize<Dictionary<string, string?>>(File.ReadAllText(_copias)) ?? [] : [];

    private void GravarCopias(Dictionary<string, string?> copias)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_copias)!);
        if (!Config.PodeGravar(_copias)) throw new IOException("Não é seguro gravar a cópia dos valores originais.");
        File.WriteAllText(_copias, JsonSerializer.Serialize(copias));
    }

    private static RegistryKey Raiz(Valor v) => v.Maquina ? Registry.LocalMachine : Registry.CurrentUser;

    private static object? Ler(Valor v)
    {
        using var chave = Raiz(v).OpenSubKey(v.Caminho);
        return chave?.GetValue(v.Nome);
    }

    private static void Escrever(Valor v, object valor)
    {
        using var chave = Raiz(v).CreateSubKey(v.Caminho);
        chave.SetValue(v.Nome, valor, valor is int ? RegistryValueKind.DWord : RegistryValueKind.String);
    }

    private static string? PlanoEmUso() =>
        Regex.Match(PowerCfg("/getactivescheme"), "[0-9a-fA-F]{8}(-[0-9a-fA-F]{4}){3}-[0-9a-fA-F]{12}") is { Success: true } m
            ? m.Value.ToLowerInvariant() : null;

    private static string PowerCfg(string argumentos) =>
        Comando.Rodar(Path.Combine(Environment.SystemDirectory, "powercfg.exe"), argumentos).Saida;
}

/// <summary>Roda um programa do Windows sem janela e devolve o que ele escreveu.</summary>
internal static class Comando
{
    public static (int Codigo, string Saida) Rodar(string programa, string argumentos)
    {
        var inicio = new ProcessStartInfo(programa, argumentos) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardInput = true };
        using var processo = Process.Start(inicio)!;
        processo.StandardInput.Close();
        var leitura = processo.StandardOutput.ReadToEndAsync();
        // Dois minutos de teto: um comando travado não pode prender o app.
        if (!processo.WaitForExit(TimeSpan.FromMinutes(2)))
        {
            processo.Kill(entireProcessTree: true);
            return (-1, "");
        }
        return (processo.ExitCode, leitura.GetAwaiter().GetResult());
    }
}

public sealed record AppDeFabrica(string Pacote, string Nome);

/// <summary>Remove só apps desta lista e só do usuário atual. Todos podem voltar pela Microsoft Store.</summary>
public static class Debloat
{
    public static readonly AppDeFabrica[] Candidatos = new (string Pacote, string Nome)[]
    {
        ("Clipchamp.Clipchamp", "Clipchamp"), ("Microsoft.BingNews", "Notícias"), ("Microsoft.BingWeather", "Clima"),
        ("Microsoft.BingSearch", "Pesquisa Bing"), ("Microsoft.GetHelp", "Obter Ajuda"), ("Microsoft.Getstarted", "Dicas"),
        ("Microsoft.MicrosoftOfficeHub", "Hub do Office"), ("Microsoft.MicrosoftSolitaireCollection", "Paciência"),
        ("Microsoft.People", "Pessoas"), ("Microsoft.PowerAutomateDesktop", "Power Automate"), ("Microsoft.Todos", "To Do"),
        ("Microsoft.WindowsFeedbackHub", "Hub de Comentários"), ("Microsoft.WindowsMaps", "Mapas"),
        ("Microsoft.ZuneVideo", "Filmes e TV"), ("Microsoft.YourPhone", "Vincular ao Celular"),
        ("Microsoft.OutlookForWindows", "Outlook (novo)"), ("Microsoft.Copilot", "Copilot"),
        ("MicrosoftCorporationII.QuickAssist", "Assistência Rápida"), ("MSTeams", "Microsoft Teams"),
        ("Microsoft.SkypeApp", "Skype"), ("Microsoft.MixedReality.Portal", "Realidade Misturada"),
        ("Microsoft.Microsoft3DViewer", "Visualizador 3D"),
    }.Select(a => new AppDeFabrica(a.Pacote, a.Nome)).ToArray();

    private static (int Codigo, string Saida) PowerShell(string comando) =>
        Comando.Rodar(Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"),
                      $"-NoProfile -NonInteractive -Command \"{comando}\"");

    public static List<AppDeFabrica> Instalados()
    {
        var presentes = PowerShell("(Get-AppxPackage).Name").Saida
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        return Candidatos.Where(c => presentes.Contains(c.Pacote)).ToList();
    }

    public static bool Remover(AppDeFabrica app) =>
        // O nome vai dentro de um comando: só os da lista.
        Candidatos.Contains(app) &&
        PowerShell($"$ErrorActionPreference='Stop'; Get-AppxPackage -Name '{app.Pacote}' | Remove-AppxPackage").Codigo == 0;
}

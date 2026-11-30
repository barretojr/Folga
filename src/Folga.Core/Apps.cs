// O que o Folga nunca toca e como junta os processos de cada app, sem lista de programas conhecidos.
using System.Diagnostics;

namespace Folga.Core;

public static class ProcessosProtegidos
{
    /// <summary>O que nunca aparece na lista nem pode ser fechado, separado por motivo.</summary>
    private static readonly HashSet<string> Nomes = new(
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

    public static bool Contem(string nome) => Nomes.Contains(nome);
}

/// <summary>Um app aberto, com todos os seus processos somados.</summary>
public sealed class AppAberto
{
    public required string Chave { get; init; }
    public required string Nome { get; init; }
    /// <summary>Preenchida quando o app é o launcher de uma loja de jogos encontrada neste PC.</summary>
    public Loja? Loja { get; init; }
    public List<Processo> Processos { get; } = [];
    public long Privada => Processos.Sum(p => p.Privada);
    public long Reservada => Processos.Sum(p => p.Reservada);
}

public sealed record Agrupamento(List<AppAberto> Apps, long SistemaPrivada);

public static class Agrupador
{
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, string> Descricoes = new(StringComparer.OrdinalIgnoreCase);
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<(int, long), string?> Caminhos = new();

    public static Agrupamento Agrupar() =>
        Agrupar(Processos.Listar(), Process.GetCurrentProcess().SessionId, Environment.ProcessId, DescricaoDoArquivo,
                CaminhoDe, Jogos.Recente());

    /// <summary>
    /// Soma por app o que é do usuário. O que é de outra sessão, protegido ou o próprio Folga vai para o total do sistema.
    /// Um processo entra no app de quem o abriu quando está instalado na pasta dele.
    /// </summary>
    public static Agrupamento Agrupar(IReadOnlyList<Processo> processos, int sessao, int proprio, Func<Processo, string?> descrever,
                                      Func<Processo, string?>? caminho = null, Biblioteca? biblioteca = null)
    {
        caminho ??= _ => null;
        biblioteca ??= Biblioteca.Vazia;
        var porId = new Dictionary<int, Processo>();
        foreach (var p in processos) porId.TryAdd(p.Id, p);

        bool DoSistema(Processo p) => p.Sessao != sessao || p.Id == proprio || ProcessosProtegidos.Contem(p.Nome);

        long sistema = 0;
        var doUsuario = new List<(Processo Processo, Processo Dono)>();
        foreach (var p in processos.Where(p => p.Id != 0))
        {
            if (DoSistema(p)) { sistema += p.Privada; continue; }
            var dono = QuemAbriu(p, porId, DoSistema, caminho, biblioteca);
            if (DoSistema(dono)) sistema += p.Privada;
            else doUsuario.Add((p, dono));
        }

        var apps = new List<AppAberto>();
        foreach (var grupo in doUsuario.GroupBy(x => x.Dono.Nome.ToLowerInvariant(), StringComparer.OrdinalIgnoreCase))
        {
            var dono = grupo.First().Dono;
            var app = new AppAberto
            {
                Chave = grupo.Key,
                Loja = grupo.Select(x => biblioteca.DoCliente(caminho(x.Dono))).FirstOrDefault(l => l != null),
                Nome = descrever(dono) is { Length: > 0 } descricao ? descricao : dono.Nome,
            };
            app.Processos.AddRange(grupo.Select(x => x.Processo));
            apps.Add(app);
        }
        return new Agrupamento(apps.OrderByDescending(a => a.Privada).ToList(), sistema);
    }

    /// <summary>
    /// Sobe pelos pais enquanto forem o mesmo programa. A janela de navegador embutida (WebView2) sempre conta no app
    /// que a abriu. Um "pai" mais novo que o filho é um número de processo reaproveitado, e aí a subida para.
    /// </summary>
    private static Processo QuemAbriu(Processo processo, Dictionary<int, Processo> porId, Func<Processo, bool> doSistema,
                                      Func<Processo, string?> caminho, Biblioteca biblioteca)
    {
        static bool Embutido(Processo p) => p.Nome.Equals("msedgewebview2", StringComparison.OrdinalIgnoreCase);

        var visitados = new HashSet<int> { processo.Id };
        var atual = processo;
        while (porId.TryGetValue(atual.IdPai, out var pai) && pai.CriadoEm <= atual.CriadoEm && visitados.Add(pai.Id))
        {
            if (!Embutido(atual) && (doSistema(pai) || !MesmoPrograma(caminho(pai), caminho(atual), biblioteca))) break;
            atual = pai;
        }
        return Embutido(atual) ? processo : atual;
    }

    private static bool MesmoPrograma(string? pai, string? filho, Biblioteca biblioteca)
    {
        // Um jogo aberto pelo launcher é outro app, mesmo instalado dentro da pasta dele.
        if (pai == null || filho == null || biblioteca.EhDeJogo(pai) != biblioteca.EhDeJogo(filho)) return false;
        return Path.GetDirectoryName(pai) is { } pasta && !PastaDeVarios(pasta) && Protecao.Dentro(filho, pasta);
    }

    /// <summary>Pastas em que programas sem relação convivem: estar nelas não diz que dois processos são o mesmo app.</summary>
    private static bool PastaDeVarios(string pasta)
    {
        if (Path.GetDirectoryName(pasta) == null) return true;
        if (Protecao.Dentro(pasta, Environment.GetFolderPath(Environment.SpecialFolder.Windows))) return true;
        string perfil = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string[] comuns =
        [
            perfil, Path.Combine(perfil, "Downloads"), Path.GetTempPath(),
            Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
        ];
        return comuns.Any(c => c.Length > 0 && Path.TrimEndingDirectorySeparator(c)
            .Equals(Path.TrimEndingDirectorySeparator(pasta), StringComparison.OrdinalIgnoreCase));
    }

    private static string? CaminhoDe(Processo p)
    {
        if (Caminhos.Count > 4000) Caminhos.Clear();
        return Caminhos.GetOrAdd((p.Id, p.CriadoEm), chave => Processos.Caminho(chave.Item1));
    }

    private static string? DescricaoDoArquivo(Processo p) =>
        CaminhoDe(p) is not { } caminho ? null : Descricoes.GetOrAdd(caminho, c =>
        {
            try { return FileVersionInfo.GetVersionInfo(c).FileDescription?.Trim() ?? ""; }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException) { return ""; }
        });
}

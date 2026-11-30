using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Folga.Core;

public enum Forcar
{
    Nunca,      // só pede para fechar, como clicar no X
    SemJanela,  // encerra o que sobrou apenas se não houver janela visível (nada esperando resposta)
    Sempre,
}

public enum Desfecho { Fechado, ContinuaAberto, BloqueadoPorJogo }

public sealed record Fechamento(string Nome, Desfecho Desfecho, string? Motivo = null);

public static class Fechador
{
    /// <summary>Nome do jogo aberto que impede fechar este app, ou null se pode fechar.</summary>
    public static string? JogoAberto(AppConhecido? app, IReadOnlyList<Processo> processos, Func<int, string?> caminho)
    {
        if (app == null) return null;
        if (app.Jogos != null)
        {
            var jogo = processos.FirstOrDefault(p => app.Jogos.Contains(p.Nome, StringComparer.OrdinalIgnoreCase));
            if (jogo != null) return jogo.Nome;
        }
        if (app.BloqueiaComJogoSteam)
            foreach (var p in processos)
                if (!app.Processos.Contains(p.Nome, StringComparer.OrdinalIgnoreCase) &&
                    caminho(p.Id)?.Contains(@"\steamapps\common\", StringComparison.OrdinalIgnoreCase) == true)
                    return p.Nome;
        return null;
    }

    /// <summary>Como o grupo de um atalho fecha cada app: launchers escondidos podem ser forçados.</summary>
    public static Forcar ModoDoGrupo(AppAberto app) => app.Conhecido?.SegundoPlano == true ? Forcar.Sempre : Forcar.SemJanela;

    public static async Task<Fechamento> FecharAsync(AppAberto app, Forcar forcar, TimeSpan espera, CancellationToken ct = default)
    {
        var agora = Processos.Listar();
        if (JogoAberto(app.Conhecido, agora, Processos.Caminho) is { } jogo)
            return new Fechamento(app.Nome, Desfecho.BloqueadoPorJogo, $"jogo aberto ({jogo})");

        if (Restantes(app, agora).Count == 0) return new Fechamento(app.Nome, Desfecho.Fechado);

        if (!PedirDesligamentoSteam(app, agora)) PedirParaFechar(Restantes(app, agora));
        var sobra = await Esperar(app, espera, ct);

        bool podeForcar = forcar == Forcar.Sempre || (forcar == Forcar.SemJanela && JanelasVisiveis(Ids(sobra)).Count == 0);
        if (sobra.Count > 0 && podeForcar)
        {
            foreach (var p in sobra) Encerrar(p);
            sobra = await Esperar(app, TimeSpan.FromSeconds(3), ct);
        }

        return sobra.Count == 0
            ? new Fechamento(app.Nome, Desfecho.Fechado)
            : new Fechamento(app.Nome, Desfecho.ContinuaAberto,
                             JanelasVisiveis(Ids(sobra)).Count > 0 ? "pode estar pedindo confirmação" : "não quis fechar");
    }

    private static HashSet<int> Ids(IEnumerable<Processo> ps) => ps.Select(p => p.Id).ToHashSet();

    /// <summary>Processos do app ainda vivos: os originais e novos com os mesmos nomes (reabertura).</summary>
    private static List<Processo> Restantes(AppAberto app, IReadOnlyList<Processo> agora)
    {
        var originais = app.Processos.Select(p => (p.Id, p.CriadoEm)).ToHashSet();
        var nomes = app.Conhecido?.Processos ?? [app.Chave];
        int sessao = app.Processos.Count > 0 ? app.Processos[0].Sessao : -1;
        return agora.Where(p => p.Id > 4 && p.Id != Environment.ProcessId && !Catalogo.Protegidos.Contains(p.Nome) &&
                                (originais.Contains((p.Id, p.CriadoEm)) ||
                                 (p.Sessao == sessao && nomes.Contains(p.Nome, StringComparer.OrdinalIgnoreCase))))
                    .ToList();
    }

    private static async Task<List<Processo>> Esperar(AppAberto app, TimeSpan espera, CancellationToken ct)
    {
        var relogio = Stopwatch.StartNew();
        while (true)
        {
            var sobra = Restantes(app, Processos.Listar());
            if (sobra.Count == 0 || relogio.Elapsed >= espera) return sobra;
            await Task.Delay(300, ct);
        }
    }

    /// <summary>A Steam tem um desligamento próprio, mais limpo que fechar a janela.</summary>
    private static bool PedirDesligamentoSteam(AppAberto app, IReadOnlyList<Processo> agora)
    {
        // Como administrador não se executa nada a partir do caminho de um processo: um programa qualquer
        // chamado steam.exe ganharia os mesmos poderes. Nesse caso fecha pela janela, como os outros.
        if (app.Chave != "steam" || Environment.IsPrivilegedProcess) return false;
        var steam = agora.FirstOrDefault(p => p.Nome.Equals("steam", StringComparison.OrdinalIgnoreCase));
        if (steam == null || Processos.Caminho(steam.Id) is not { } exe) return false;
        try { Process.Start(new ProcessStartInfo(exe, "-shutdown") { UseShellExecute = false })?.Dispose(); return true; }
        catch { return false; }
    }

    private static void PedirParaFechar(IEnumerable<Processo> processos)
    {
        foreach (var janela in JanelasVisiveis(Ids(processos))) PostMessage(janela, 0x0010 /* WM_CLOSE */, 0, 0);
    }

    private static void Encerrar(Processo alvo)
    {
        // Confere de novo que o PID ainda é o mesmo processo antes de encerrar.
        if (!Processos.Listar().Any(p => p.Id == alvo.Id && p.CriadoEm == alvo.CriadoEm)) return;
        try { using var p = Process.GetProcessById(alvo.Id); p.Kill(); }
        catch { /* já saiu, ou é de administrador: aparece como "continua aberto" */ }
    }

    private static List<IntPtr> JanelasVisiveis(HashSet<int> ids)
    {
        var janelas = new List<IntPtr>();
        if (ids.Count == 0) return janelas;
        EnumWindows((h, _) =>
        {
            GetWindowThreadProcessId(h, out int id);
            if (ids.Contains(id) && IsWindowVisible(h) && GetWindowTextLength(h) > 0) janelas.Add(h);
            return true;
        }, 0);
        return janelas;
    }

    private delegate bool EnumProc(IntPtr h, nint p);
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumProc cb, nint p);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr h, out int id);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowTextLength(IntPtr h);
    [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr h, uint msg, nint w, nint l);
}

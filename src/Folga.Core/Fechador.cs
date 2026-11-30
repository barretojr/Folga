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
    /// <summary>Nome do jogo aberto que impede fechar o launcher desta loja, ou null se pode fechar.</summary>
    /// <param name="executaveis">usado quando o Windows (ou um anti-cheat) não informa o caminho do processo</param>
    public static string? JogoAberto(Loja? loja, IReadOnlyList<Processo> processos, Func<int, string?> caminho,
                                     Biblioteca biblioteca, Func<Jogo, IEnumerable<string>>? executaveis = null)
    {
        if (loja == null) return null;
        var jogos = biblioteca.Jogos.Where(j => j.Loja == loja.Nome).ToList();
        var pastas = jogos.Select(j => j.Pasta).Concat(loja.PastasDeJogos).ToList();
        HashSet<string>? nomes = null;
        foreach (var p in processos)
        {
            if (caminho(p.Id) is { } onde)
            {
                if (pastas.Any(pasta => Protecao.Dentro(onde, pasta))) return p.Nome;
            }
            else if ((nomes ??= jogos.SelectMany(executaveis ?? Jogos.Executaveis).ToHashSet(StringComparer.OrdinalIgnoreCase))
                     .Contains(p.Nome)) return p.Nome;
        }
        return null;
    }

    /// <summary>Como o grupo fecha cada app: um launcher pode ser forçado; os outros, só se não houver janela esperando.</summary>
    public static Forcar ModoDoGrupo(AppAberto app) => app.Loja != null ? Forcar.Sempre : Forcar.SemJanela;

    public static async Task<Fechamento> FecharAsync(AppAberto app, Forcar forcar, TimeSpan espera, CancellationToken ct = default)
    {
        var agora = Processos.Listar();
        if (app.Loja != null && JogoAberto(app.Loja, agora, Processos.Caminho, Jogos.Ler()) is { } jogo)
            return new Fechamento(app.Nome, Desfecho.BloqueadoPorJogo, $"jogo aberto ({jogo})");

        if (Restantes(app, agora).Count == 0) return new Fechamento(app.Nome, Desfecho.Fechado);

        if (!PedirParaSair(app)) PedirParaFechar(Restantes(app, agora));
        var sobra = await Esperar(app, espera, ct);

        bool podeForcar = forcar == Forcar.Sempre || (forcar == Forcar.SemJanela && !AlguemEsperaResposta(Ids(sobra)));
        if (sobra.Count > 0 && podeForcar)
        {
            foreach (var p in sobra) Encerrar(p);
            sobra = await Esperar(app, TimeSpan.FromSeconds(3), ct);
        }

        return sobra.Count == 0
            ? new Fechamento(app.Nome, Desfecho.Fechado)
            : new Fechamento(app.Nome, Desfecho.ContinuaAberto,
                             Voltou(app, sobra) ? "foi encerrado, mas voltou sozinho"
                             : AlguemEsperaResposta(Ids(sobra)) ? "pode estar pedindo confirmação" : "não quis fechar");
    }

    public static bool Voltou(AppAberto app, IReadOnlyList<Processo> sobra)
    {
        var originais = app.Processos.Select(p => (p.Id, p.CriadoEm)).ToHashSet();
        return sobra.Count > 0 && !sobra.Any(p => originais.Contains((p.Id, p.CriadoEm)));
    }

    private static HashSet<int> Ids(IEnumerable<Processo> ps) => ps.Select(p => p.Id).ToHashSet();

    /// <summary>Processos do app ainda vivos: os originais e novos com os mesmos nomes (reabertura).</summary>
    private static List<Processo> Restantes(AppAberto app, IReadOnlyList<Processo> agora)
    {
        var originais = app.Processos.Select(p => (p.Id, p.CriadoEm)).ToHashSet();
        int sessao = app.Processos.Count > 0 ? app.Processos[0].Sessao : -1;
        return agora.Where(p => p.Id > 4 && p.Id != Environment.ProcessId && !ProcessosProtegidos.Contem(p.Nome) &&
                                (originais.Contains((p.Id, p.CriadoEm)) ||
                                 (p.Sessao == sessao && p.Nome.Equals(app.Chave, StringComparison.OrdinalIgnoreCase))))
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

    /// <summary>Alguns launchers têm um comando próprio de saída, mais limpo que fechar a janela.</summary>
    private static bool PedirParaSair(AppAberto app)
    {
        // Como administrador não se executa o programa de uma pasta que o usuário comum pode alterar:
        // ele ganharia os mesmos poderes. Nesse caso fecha pela janela, como os outros.
        if (app.Loja is not { Executavel: { } exe, ArgumentoDeSaida: { } argumento } || Environment.IsPrivilegedProcess) return false;
        if (!app.Processos.Any(p => string.Equals(Processos.Caminho(p.Id), exe, StringComparison.OrdinalIgnoreCase))) return false;
        try { Process.Start(new ProcessStartInfo(exe, argumento) { UseShellExecute = false })?.Dispose(); return true; }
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

    /// <summary>
    /// Há janela que possa estar perguntando algo? Camadas que deixam o clique passar, e as de ferramenta que nunca
    /// recebem foco, são overlays: não esperam resposta de ninguém.
    /// </summary>
    private static bool AlguemEsperaResposta(HashSet<int> ids)
    {
        const long Transparente = 0x20, Ferramenta = 0x80, SemFoco = 0x08000000;
        return JanelasVisiveis(ids).Any(h =>
        {
            long estilo = GetWindowLongPtr(h, -20 /* GWL_EXSTYLE */);
            return (estilo & Transparente) == 0 && (estilo & (Ferramenta | SemFoco)) != (Ferramenta | SemFoco);
        });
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
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] private static extern nint GetWindowLongPtr(IntPtr h, int indice);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowTextLength(IntPtr h);
    [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr h, uint msg, nint w, nint l);
}

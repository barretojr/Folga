// FPS pelo rastreamento de eventos do Windows (ETW): cada quadro entregue à tela gera um evento "Present".
// Nada é injetado no jogo.
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Diagnostics.Tracing;
using Microsoft.Diagnostics.Tracing.Session;

namespace Folga.Core;

/// <param name="QuadroMs">média do último segundo</param>
/// <param name="Tempos">duração dos últimos quadros, para o gráfico</param>
public sealed record Fps(string Processo, double Atual, double Baixo1, double QuadroMs, IReadOnlyList<double> Tempos);

/// <summary>Estatística de uma sequência de instantes de quadro. Separada para poder ser testada sem ETW.</summary>
public static class ContaDeQuadros
{
    /// <param name="instantes">momento de cada quadro, em milissegundos, em ordem</param>
    public static (double Fps, double Baixo1, double QuadroMs, double[] Tempos)? Medir(IReadOnlyList<double> instantes)
    {
        if (instantes.Count < 3) return null;
        var duracoes = new double[instantes.Count - 1];
        for (int i = 1; i < instantes.Count; i++) duracoes[i - 1] = instantes[i] - instantes[i - 1];

        // FPS: quantos intervalos couberam no último segundo.
        double soma = 0;
        int quantos = 0;
        for (int i = duracoes.Length - 1; i >= 0 && soma < 1000; i--, quantos++) soma += duracoes[i];
        double fps = soma > 0 ? quantos * 1000 / soma : 0;

        // "1% low": o ritmo do quadro que só 1% dos outros supera em demora.
        var emOrdem = duracoes.Order().ToArray();
        double lento = emOrdem[Math.Min(emOrdem.Length - 1, (int)Math.Ceiling(emOrdem.Length * 0.99) - 1)];
        return (fps, lento > 0 ? 1000 / lento : 0, fps > 0 ? 1000 / fps : 0, duracoes);
    }

    /// <summary>
    /// No último segundo: o quadro mais demorado e quantos travaram, ou seja, levaram mais que o dobro do quadro
    /// do meio e mais de 25 ms. A média por segundo esconde esses.
    /// </summary>
    public static (double PiorMs, int Engasgos) Tropecos(IReadOnlyList<double> duracoes)
    {
        var ultimos = new List<double>();
        double soma = 0;
        for (int i = duracoes.Count - 1; i >= 0 && soma < 1000; i--) { ultimos.Add(duracoes[i]); soma += duracoes[i]; }
        if (ultimos.Count == 0) return (0, 0);
        ultimos.Sort();
        double meio = ultimos[ultimos.Count / 2];
        return (ultimos[^1], ultimos.Count(d => d > 25 && d > meio * 2));
    }
}

/// <summary>Quadros do programa que está na frente. Exige administrador.</summary>
public sealed class Quadros : IDisposable
{
    // Provedores de eventos do Windows e o número do evento "começou a apresentar" de cada um.
    private static readonly (Guid Provedor, int Evento)[] Apresentacoes =
    [
        (new Guid("ca11c036-0102-4a2d-a6ad-f03cfed5d3c9"), 42), // Microsoft-Windows-DXGI (DirectX 10 a 12)
        (new Guid("783aca0a-790e-4d7f-8451-aa850511c6b9"), 1),  // Microsoft-Windows-D3D9
    ];
    private const double JanelaMs = 10_000;

    private sealed class Historico
    {
        public readonly Queue<double> Instantes = new();
        public long UltimoAviso;
    }

    private static readonly TimeSpan Silencio = TimeSpan.FromSeconds(10), EntreTentativas = TimeSpan.FromSeconds(3);

    private readonly Dictionary<int, Historico> _porProcesso = [];
    private readonly object _trava = new();
    private TraceEventSession? _escuta;
    private long _pedidoEm, _eventoEm, _tentativaEm;

    public string? Falha { get; private set; }

    public Fps? PrimeiroPlano()
    {
        if (!Environment.IsPrivilegedProcess) return null;
        _pedidoEm = Stopwatch.GetTimestamp();
        GarantirEscuta();

        GetWindowThreadProcessId(GetForegroundWindow(), out int processo);
        if (processo == 0 || processo == Environment.ProcessId) return null;

        double[] instantes;
        lock (_porProcesso)
        {
            // Sem quadro novo há 2 s: o programa parou de desenhar.
            if (!_porProcesso.TryGetValue(processo, out var h) || Stopwatch.GetElapsedTime(h.UltimoAviso).TotalSeconds > 2) return null;
            instantes = [.. h.Instantes];
        }
        if (ContaDeQuadros.Medir(instantes) is not var (fps, baixo, ms, tempos)) return null;
        try
        {
            using var p = Process.GetProcessById(processo);
            return new Fps(p.ProcessName, fps, baixo, ms, tempos);
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException) { return null; }
    }

    private void GarantirEscuta()
    {
        lock (_trava)
        {
            if (_escuta != null && Stopwatch.GetElapsedTime(Math.Max(Interlocked.Read(ref _eventoEm), _tentativaEm)) > Silencio) Largar(derrubar: true);
            if (_escuta == null && (_tentativaEm == 0 || Stopwatch.GetElapsedTime(_tentativaEm) > EntreTentativas)) Escutar();
        }
    }

    private void Escutar()
    {
        _tentativaEm = Stopwatch.GetTimestamp();
        try
        {
            // Criar com o mesmo nome derruba uma sessão que tenha sobrado de um fechamento à força.
            var sessao = new TraceEventSession("Folga-Quadros") { StopOnDispose = true };
            foreach (var (provedor, _) in Apresentacoes) sessao.EnableProvider(provedor, TraceEventLevel.Informational);
            sessao.Source.AllEvents += Anotar;
            var leitura = new Thread(() =>
            {
                try { sessao.Source.Process(); }
                catch (Exception e) when (e is ObjectDisposedException or InvalidOperationException or COMException) { }
                lock (_trava)
                    if (ReferenceEquals(_escuta, sessao)) Largar(derrubar: false);
            }) { IsBackground = true, Name = "Folga quadros" };
            _escuta = sessao;
            Falha = null;
            leitura.Start();
        }
        catch (Exception e) when (e is UnauthorizedAccessException or COMException or InvalidOperationException)
        {
            Falha = "Não consegui escutar os quadros: " + e.Message;
        }
    }

    private void Largar(bool derrubar)
    {
        if (_escuta is not { } sessao) return;
        _escuta = null;
        sessao.StopOnDispose = derrubar;
        try { sessao.Dispose(); }
        catch (Exception e) when (e is COMException or InvalidOperationException) { }
    }

    private void Anotar(TraceEvent evento)
    {
        Interlocked.Exchange(ref _eventoEm, Stopwatch.GetTimestamp());
        if (Array.IndexOf(Apresentacoes, (evento.ProviderGuid, (int)evento.ID)) < 0) return;
        double agora = evento.TimeStampRelativeMSec;
        lock (_porProcesso)
        {
            if (!_porProcesso.TryGetValue(evento.ProcessID, out var h)) _porProcesso[evento.ProcessID] = h = new Historico();
            h.Instantes.Enqueue(agora);
            while (agora - h.Instantes.Peek() > JanelaMs) h.Instantes.Dequeue();
            h.UltimoAviso = Stopwatch.GetTimestamp();
        }
    }

    public void DescansarSeParado(TimeSpan tempo)
    {
        if (_escuta != null && Stopwatch.GetElapsedTime(_pedidoEm) > tempo) Dispose();
    }

    public void Dispose()
    {
        lock (_trava)
        {
            Largar(derrubar: true);
            _tentativaEm = 0;
        }
        lock (_porProcesso) _porProcesso.Clear();
    }

    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr janela, out int processo);
}

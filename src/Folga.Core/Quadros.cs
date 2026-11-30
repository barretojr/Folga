// Medição de FPS adaptada de FrameMonitor.cs do ResetExplode (MIT, © Gustavo).
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Diagnostics.Tracing;
using Microsoft.Diagnostics.Tracing.Session;

namespace Folga.Core;

/// <param name="QuadroMs">média do último segundo</param>
/// <param name="Tempos">duração dos últimos quadros, para o gráfico</param>
public sealed record Fps(string Processo, double Atual, double Baixo1, double QuadroMs, IReadOnlyList<double> Tempos);

/// <summary>FPS do programa em primeiro plano pelos eventos "Present" do Windows, sem injetar nada. Exige administrador.</summary>
public sealed class Quadros : IDisposable
{
    private static readonly Guid Dxgi = new("CA11C036-0102-4A2D-A6AD-F03CFED5D3C9");
    private static readonly Guid D3D9 = new("783ACA0A-790E-4D7F-8451-AA850511C6B9");

    private readonly object _trava = new();
    private readonly Dictionary<int, Queue<double>> _quadros = [];
    private readonly Dictionary<int, long> _visto = [];
    private TraceEventSession? _sessao;
    private DateTime _pedido;

    public Fps? PrimeiroPlano()
    {
        if (!Environment.IsPrivilegedProcess) return null;
        _pedido = DateTime.UtcNow;
        Iniciar();
        GetWindowThreadProcessId(GetForegroundWindow(), out int id);
        if (id == 0 || id == Environment.ProcessId) return null;
        double[] t;
        lock (_trava)
        {
            if (!_quadros.TryGetValue(id, out var fila) || fila.Count < 3) return null;
            if (Stopwatch.GetElapsedTime(_visto[id]).TotalSeconds > 2) return null;
            t = fila.ToArray();
        }
        int primeiro = Array.FindIndex(t, x => x >= t[^1] - 1000);
        double janela = t[^1] - t[primeiro];
        var emOrdem = t.Skip(1).Select((x, i) => x - t[i]).ToArray();
        var tempos = emOrdem.Order().ToArray();
        double p99 = tempos[Math.Min(tempos.Length - 1, (int)(tempos.Length * 0.99))];
        string nome;
        try { using var p = Process.GetProcessById(id); nome = p.ProcessName; }
        catch (ArgumentException) { return null; }
        double fps = janela > 0 ? (t.Length - 1 - primeiro) * 1000 / janela : 0;
        return new Fps(nome, fps, p99 > 0 ? 1000 / p99 : 0, fps > 0 ? 1000 / fps : 0, emOrdem);
    }

    private void Iniciar()
    {
        if (_sessao != null) return;
        try
        {
            var sessao = new TraceEventSession("Folga-Quadros", TraceEventSessionOptions.Create) { StopOnDispose = true };
            sessao.EnableProvider(Dxgi, TraceEventLevel.Informational);
            sessao.EnableProvider(D3D9, TraceEventLevel.Informational);
            sessao.Source.AllEvents += e =>
            {
                int evento = (int)e.ID;
                if (!((e.ProviderGuid == Dxgi && evento == 42) || (e.ProviderGuid == D3D9 && evento == 1))) return;
                double agora = e.TimeStampRelativeMSec;
                lock (_trava)
                {
                    if (!_quadros.TryGetValue(e.ProcessID, out var fila)) _quadros[e.ProcessID] = fila = new Queue<double>();
                    fila.Enqueue(agora);
                    while (fila.Count > 0 && fila.Peek() < agora - 10_000) fila.Dequeue();
                    _visto[e.ProcessID] = Stopwatch.GetTimestamp();
                }
            };
            new Thread(() => { try { sessao.Source.Process(); } catch (Exception) { /* sessão encerrada */ } }) { IsBackground = true }.Start();
            _sessao = sessao;
        }
        catch (Exception e) when (e is UnauthorizedAccessException or COMException or InvalidOperationException) { }
    }

    public void DescansarSeParado(TimeSpan tempo)
    {
        if (_sessao != null && DateTime.UtcNow - _pedido > tempo) Dispose();
    }

    public void Dispose()
    {
        _sessao?.Dispose();
        _sessao = null;
        lock (_trava) { _quadros.Clear(); _visto.Clear(); }
    }

    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr h, out int id);
}

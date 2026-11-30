using System.Diagnostics;
using System.Windows.Threading;
using Folga.Core;

namespace Folga;

public partial class App
{
    private DispatcherTimer? _relogioDosProcessos;
    private HashSet<(int, long)> _vistos = [];
    private bool _aplicando;

    public void LigarAjustesDeProcesso()
    {
        if (!Config.ProcessoPorJogo.Values.Any(o => o.MexeNoProcesso))
        {
            _relogioDosProcessos?.Stop();
            return;
        }
        _vistos = [];
        if (_relogioDosProcessos == null)
        {
            _relogioDosProcessos = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
            _relogioDosProcessos.Tick += async (_, _) => await AjustarProcessos();
        }
        _relogioDosProcessos.Start();
    }

    private async Task AjustarProcessos()
    {
        if (_aplicando) return;
        _aplicando = true;
        try
        {
            var ajustes = Config.ProcessoPorJogo.Where(a => a.Value.MexeNoProcesso).ToList();
            var vistos = _vistos;
            _vistos = await Task.Run(() => Ajustar(ajustes, vistos));
        }
        catch (Exception e) { Falhas.Registrar(e, "ajuste de processo do jogo", Contexto()); _relogioDosProcessos?.Stop(); }
        finally { _aplicando = false; }
    }

    private static HashSet<(int, long)> Ajustar(List<KeyValuePair<string, OpcoesDeProcesso>> ajustes, HashSet<(int, long)> vistos)
    {
        var agora = new HashSet<(int, long)>();
        var nucleos = ProcessoDoJogo.Nucleos();
        var biblioteca = new Biblioteca([], ajustes.Select(a => new Jogo("", a.Key, a.Key, null)).ToList());
        foreach (var p in Processos.Listar())
        {
            agora.Add((p.Id, p.CriadoEm));
            if (vistos.Contains((p.Id, p.CriadoEm)) || p.Id <= 4) continue;
            if (Processos.Caminho(p.Id) is not { } caminho) continue;
            if (HistoricoDeFps.AcharJogo(p.Nome, caminho, biblioteca, _ => []) is not { } jogo) continue;
            try
            {
                using var processo = Process.GetProcessById(p.Id);
                ProcessoDoJogo.Aplicar(processo, nucleos, ajustes.First(a => a.Key == jogo.Pasta).Value);
            }
            catch (ArgumentException) { }
        }
        return agora;
    }
}

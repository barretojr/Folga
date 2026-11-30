using System.Diagnostics;
using System.Windows.Threading;
using Folga.Core;

namespace Folga;

public partial class App
{
    private DispatcherTimer? _relogioDoFps;
    private ColetaDeFps? _coleta;
    private (int Processo, Jogo? Jogo) _naFrente;
    private int _processoDoJogo;
    private bool _registrando;

    public void LigarRegistroDeFps()
    {
        if (!Config.RegistrarFps || !Environment.IsPrivilegedProcess)
        {
            _relogioDoFps?.Stop();
            GuardarPartida();
            return;
        }
        if (_relogioDoFps == null)
        {
            _relogioDoFps = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _relogioDoFps.Tick += async (_, _) => await RegistrarSegundo();
        }
        _relogioDoFps.Start();
    }

    private async Task RegistrarSegundo()
    {
        if (_registrando) return;
        _registrando = true;
        try
        {
            if (_coleta != null && !await Task.Run(() => Vivo(_processoDoJogo))) GuardarPartida();

            int processo = HistoricoDeFps.ProcessoNaFrente();
            if (processo != _naFrente.Processo) _naFrente = (processo, await Task.Run(() => JogoDoProcesso(processo)));
            if (_naFrente.Jogo is not { } jogo) return;

            if (await Task.Run(Quadros.PrimeiroPlano) is not { } fps || HistoricoDeFps.ProcessoNaFrente() != processo) return;
            if (_coleta?.Jogo.Pasta != jogo.Pasta) GuardarPartida();
            _coleta ??= new ColetaDeFps(jogo);
            _processoDoJogo = processo;
            _coleta.Adicionar(fps.Atual, fps.Baixo1);
        }
        catch (Exception e)
        {
            Falhas.Registrar(e, "registro de FPS", Contexto());
            _relogioDoFps?.Stop();
        }
        finally { _registrando = false; }
    }

    private static Jogo? JogoDoProcesso(int processo)
    {
        if (processo == 0 || processo == Environment.ProcessId) return null;
        try
        {
            using var p = Process.GetProcessById(processo);
            return HistoricoDeFps.AcharJogo(p.ProcessName, Processos.Caminho(processo), Jogos.Recente(), Jogos.Executaveis);
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException) { return null; }
    }

    private static bool Vivo(int processo)
    {
        try { using var p = Process.GetProcessById(processo); return true; }
        catch (ArgumentException) { return false; }
    }

    private void GuardarPartida()
    {
        if (_coleta is not { } coleta) return;
        _coleta = null;
        if (coleta.Segundos < ColetaDeFps.MinimoDeSegundos) return;
        try
        {
            var m = Maquina.Ler();
            var pc = new PecasDoPc(MeuPc.Processador(), m.Gpu, (int)Math.Round(m.VramBytes / 1073741824.0),
                                   (int)Math.Round(m.RamBytes / 1073741824.0), m.Largura, m.Altura, m.Hertz,
                                   Driver.Ler(m.Gpu)?.Versao ?? "");
            if (coleta.Fechar(pc, Versao) is { } sessao) HistoricoDeFps.Anotar(sessao);
        }
        catch (Exception e) { Falhas.Registrar(e, "registro de FPS", Contexto()); }
    }
}

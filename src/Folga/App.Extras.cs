using System.Net.Http;
using System.Windows.Threading;
using Folga.Core;

namespace Folga;

/// <summary>Monitor de quadros, aviso de driver de vídeo e relatórios de erro.</summary>
public partial class App
{
    private Sobreposicao? _sobreposicao;

    public bool MonitorLigado => _sobreposicao != null;
    public event Action? MonitorMudou;

    public void AlternarMonitor()
    {
        if (_sobreposicao != null) { _sobreposicao.Close(); return; }
        _sobreposicao = new Sobreposicao(this);
        _sobreposicao.Closed += (_, _) => { _sobreposicao = null; MonitorMudou?.Invoke(); };
        _sobreposicao.Show();
        MonitorMudou?.Invoke();
    }

    /// <summary>Instalado e último disponível. null = não achei a placa de vídeo.</summary>
    public static async Task<(DriverInstalado Instalado, SituacaoDoDriver Situacao)?> ConferirDriver()
    {
        var instalado = await Task.Run(() => Driver.Ler(Maquina.Ler().Gpu));
        if (instalado == null) return null;
        using var cliente = Atualizacao.Cliente();
        cliente.Timeout = TimeSpan.FromSeconds(30);
        return (instalado, await Driver.Verificar(instalado, cliente));
    }

    /// <summary>Uma vez ao abrir: avisa de cada driver novo só uma vez.</summary>
    private async Task AvisarDriverNovo()
    {
        try
        {
            if (await ConferirDriver() is not var (_, situacao) || situacao.Nova != true) return;
            if (Config.DriverAvisado == situacao.UltimaVersao) return;
            Config.DriverAvisado = situacao.UltimaVersao ?? "";
            Config.Salvar();
            _bandeja?.Avisar("Driver de vídeo novo", situacao.Mensagem + " Veja em Ferramentas.");
        }
        catch (Exception) { /* o aviso é opcional: em Ferramentas dá para verificar na mão */ }
    }


}

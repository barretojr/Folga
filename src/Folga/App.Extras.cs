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
        catch (Exception e) { Falhas.Registrar(e, "verificação do driver", Contexto()); }
    }

    private static string Contexto()
    {
        string placa = "";
        try
        {
            var m = Maquina.Ler();
            placa = m.Descrever() + (Driver.Ler(m.Gpu) is { } d ? $" · driver {d.Versao}" : "");
        }
        catch (Exception) { /* sem o hardware o relatório ainda vale */ }
        return $"Folga {Versao} · {Environment.OSVersion.VersionString} · administrador: {(Environment.IsPrivilegedProcess ? "sim" : "não")}\n{placa}";
    }

    private void CapturarErros()
    {
        DispatcherUnhandledException += (_, args) =>
        {
            args.Handled = true;
            Falhas.Registrar(args.Exception, "tela", Contexto());
            AtualizacaoMudou?.Invoke();
            System.Windows.MessageBox.Show(args.Exception.Message + "\n\nGuardei um relatório. Abra o painel para ver ou enviar.",
                                           "Folga: algo deu errado");
        };
        // Erros fora da tela: o Windows ainda encerra o app, mas o relatório fica para a próxima abertura.
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            if (args.ExceptionObject is Exception e) Falhas.Registrar(e, "segundo plano (o app fechou)", Contexto());
        };
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            args.SetObserved();
            Falhas.Registrar(args.Exception, "tarefa", Contexto());
        };
    }
}

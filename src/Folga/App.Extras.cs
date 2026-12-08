using System.Net.Http;
using System.Windows.Threading;
using Folga.Core;

namespace Folga;

/// <summary>Monitor de quadros, aviso de driver de vídeo e relatórios de erro.</summary>
public partial class App
{
    private Sobreposicao? _sobreposicao;

    /// <summary>Pergunta (ou avisa, se abriu na bandeja) a cada abertura enquanto o driver não estiver instalado.</summary>
    private async Task OferecerPawnIo(bool naBandeja)
    {
        if (PawnIo.Instalado()) return;
        if (naBandeja || _janela == null)
        {
            _bandeja?.Avisar("Falta o driver dos sensores", "Abra o Folga e vá em Sensores para instalar o PawnIO.");
            return;
        }
        if (!Dialogo.Perguntar(_janela, "Instalar o driver dos sensores?",
                "Sem o PawnIO o Folga não lê temperatura, consumo e clock da CPU nem as ventoinhas.\n\n" +
                "É um programa gratuito de outro autor (namazso.eu), instalado pelo winget. O Windows vai pedir permissão.",
                "Instalar")) return;
        _bandeja?.Avisar("Instalando o PawnIO", "Pode levar um minuto.");
        _bandeja?.Avisar("PawnIO", await InstalarPawnIo());
    }

    private AssistenteInicial? _assistente;

    /// <summary>Primeira abertura, ou "Refazer a configuração inicial" em Ajustes. Só com o painel aberto, porque é ele o dono da janela.</summary>
    public void AbrirConfiguracaoInicial()
    {
        if (_assistente != null) { _assistente.Activate(); return; }
        if (_janela == null) return;
        _assistente = new AssistenteInicial(this, _janela);
        _assistente.Closed += (_, _) => _assistente = null;
        _assistente.ShowDialog();
    }

    /// <returns>frase com o que aconteceu</returns>
    public async Task<string> InstalarPawnIo()
    {
        if (!await PawnIo.Instalar()) return "Não consegui instalar. Baixe em pawnio.eu e abra o Folga de novo.";
        Sensores.Dispose(); // reabre os sensores já com o driver
        return Environment.IsPrivilegedProcess ? "PawnIO instalado." : "PawnIO instalado. Os sensores da CPU ainda pedem o Folga como administrador.";
    }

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
        if (!Config.UsarInternet) return;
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

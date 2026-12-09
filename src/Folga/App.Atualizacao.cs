using System.Diagnostics;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Windows.Threading;
using Folga.Core;
using Microsoft.Win32;

namespace Folga;

public partial class App
{
    private static readonly TimeSpan EntreGatilhos = TimeSpan.FromMinutes(2);

    private readonly Atualizacao.Consulta _consulta = new();
    private DispatcherTimer? _procura;
    private DateTime? _ultimaProcura, _avisadaEm;
    private Version? _avisada;
    private bool _atualizando, _procurando;

    public DateTime? UltimaProcura => _ultimaProcura;

    /// <summary>Versão mais nova encontrada, se houver.</summary>
    public Novidade? Novidade { get; private set; }

    /// <summary>Muda quando há novidade ou o andamento da atualização anda.</summary>
    public event Action? AtualizacaoMudou;

    public string AndamentoDaAtualizacao { get; private set; } = "";

    /// <summary>O portátil é um arquivo só: não tem o Folga.dll do lado.</summary>
    private static bool Portatil =>
        Environment.ProcessPath is { } exe && exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) &&
        !File.Exists(Path.Combine(Path.GetDirectoryName(exe)!, "Folga.dll"));

    // Portátil aberto como administrador não troca o próprio arquivo: a pasta dele não é protegida.
    private static bool SabeSeAtualizar => Instalado || (Portatil && !Environment.IsPrivilegedProcess);

    private static string PastaDeBaixados => Path.Combine(AppContext.BaseDirectory, "atualizacao");

    private void IniciarAtualizacao()
    {
        ApagarSobras();
        _procura = new DispatcherTimer { Interval = TimeSpan.FromMinutes(1) };
        _procura.Tick += async (_, _) =>
        {
            await ProcurarSePassou(TimeSpan.FromMinutes(Math.Max(15, Config.MinutosEntreProcuras)));
            await InstalarSemAtrapalhar();
            await MostrarAvisos();
            await BuscarPecas();
            await EnviarTelemetria();
        };
        _procura.Start();
        SystemEvents.PowerModeChanged += AoMudarEnergia;
        SystemEvents.SessionSwitch += AoMudarSessao;
        NetworkChange.NetworkAvailabilityChanged += AoMudarRede;
        if (Config.UsarInternet) _ = ProcurarAtualizacao(aoAbrir: true);
    }

    private void PararDeProcurar()
    {
        _procura?.Stop();
        SystemEvents.PowerModeChanged -= AoMudarEnergia;
        SystemEvents.SessionSwitch -= AoMudarSessao;
        NetworkChange.NetworkAvailabilityChanged -= AoMudarRede;
    }

    private void AoMudarEnergia(object sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Resume) ProcurarDaquiAPouco();
    }

    private void AoMudarSessao(object sender, SessionSwitchEventArgs e)
    {
        if (e.Reason == SessionSwitchReason.SessionUnlock) ProcurarDaquiAPouco();
    }

    private void AoMudarRede(object? sender, NetworkAvailabilityEventArgs e)
    {
        if (e.IsAvailable) ProcurarDaquiAPouco();
    }

    private void ProcurarDaquiAPouco() => Dispatcher.BeginInvoke(async () =>
    {
        await Task.Delay(TimeSpan.FromSeconds(20));
        await ProcurarSePassou(EntreGatilhos);
    });

    private async Task ProcurarSePassou(TimeSpan intervalo)
    {
        if (Config.UsarInternet && Atualizacao.HoraDeProcurar(_ultimaProcura, DateTime.Now, intervalo))
            await ProcurarAtualizacao(aoAbrir: false);
    }

    private async Task InstalarSemAtrapalhar()
    {
        if (!Config.AtualizarSemAtrapalhar || !Config.UsarInternet || !SabeSeAtualizar || Novidade is not { } nova) return;
        if (_atualizando || _janela != null || _sobreposicao != null || _fechandoGrupo || MedindoGargalo || TestandoRede || IaPensando != null) return;
        if (Config.TentouAtualizarPara == nova.Versao.ToString()) return;
        try
        {
            if (await Task.Run(JogandoAgora)) return;
        }
        catch (Exception e)
        {
            Falhas.Registrar(e, "atualização", Contexto());
            return;
        }
        await InstalarSozinho(nova);
    }

    private async Task InstalarSozinho(Novidade nova)
    {
        Config.TentouAtualizarPara = nova.Versao.ToString();
        Config.Salvar();
        _bandeja?.Avisar($"Atualizando o Folga para {nova.Versao}", "Ele fecha e reabre sozinho.");
        await Atualizar();
    }

    private static void ApagarSobras()
    {
        try
        {
            if (Instalado && Directory.Exists(PastaDeBaixados)) Directory.Delete(PastaDeBaixados, recursive: true);
            if (Portatil)
            {
                File.Delete(Environment.ProcessPath + ".antigo");
                File.Delete(Environment.ProcessPath + ".novo");
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } // fica para a próxima
    }

    /// <returns>frase para mostrar em Ajustes</returns>
    public async Task<string> ProcurarAtualizacao(bool aoAbrir)
    {
        if (_atualizando) return AndamentoDaAtualizacao;
        if (_procurando) return "Já estou procurando…";
        _procurando = true;
        _ultimaProcura = DateTime.Now;
        try
        {
            using var cliente = Atualizacao.Cliente();
            cliente.Timeout = TimeSpan.FromSeconds(30);
            var atual = Version.Parse(Versao);
            var liberada = _publicacoes != null ? await _publicacoes.VersaoLiberada(Config.ReceberTestes) : null;
            Novidade = liberada != null && liberada <= atual ? null
                : await _consulta.Procurar(cliente, atual, Config.ReceberTestes, teto: liberada);
        }
        catch (HttpRequestException e) when (e.StatusCode is System.Net.HttpStatusCode.Forbidden or System.Net.HttpStatusCode.TooManyRequests)
        {
            return "O GitHub pediu para esperar um pouco. Tento de novo na próxima hora.";
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException
                                      or KeyNotFoundException or InvalidOperationException)
        {
            return "Não consegui falar com o GitHub. Tento de novo mais tarde.";
        }
        finally { _procurando = false; }
        _bandeja?.MostrarNovidade(Novidade?.Versao.ToString());
        AtualizacaoMudou?.Invoke();
        if (Novidade is not { } nova) return $"Você já está na versão mais nova ({Versao}).";

        // Se já tentou esta versão ao abrir e continua na antiga, só avisa: nada de ficar em laço.
        if (aoAbrir && Config.AtualizarAoAbrir && SabeSeAtualizar && Config.TentouAtualizarPara != nova.Versao.ToString())
            await InstalarSozinho(nova);
        else if (_avisada != nova.Versao || Atualizacao.HoraDeProcurar(_avisadaEm, DateTime.Now, TimeSpan.FromHours(24)))
        {
            (_avisada, _avisadaEm) = (nova.Versao, DateTime.Now);
            _bandeja?.Avisar($"Folga {nova.Versao} disponível", "Clique para abrir o painel e atualizar.");
        }
        return $"Há uma versão nova: {nova.Versao}.";
    }

    public async Task Atualizar()
    {
        if (_atualizando || _fechandoGrupo || Novidade is not { } nova) return;
        string? url = Instalado ? nova.Instalador : nova.Portatil;
        if (!SabeSeAtualizar || url == null || nova.Somas == null)
        {
            // Sem como trocar com segurança: abre a página da versão, pelo Explorer (sem administrador).
            string explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
            Process.Start(new ProcessStartInfo(explorer, nova.Pagina) { UseShellExecute = false })?.Dispose();
            return;
        }

        _atualizando = true;
        try
        {
            Andar($"Baixando a versão {nova.Versao}…");
            using var cliente = Atualizacao.Cliente();
            if (Instalado)
            {
                // Dentro de Arquivos de Programas: um programa comum não consegue trocar o instalador baixado.
                Directory.CreateDirectory(PastaDeBaixados);
                string instalador = Path.Combine(PastaDeBaixados, $"Folga-{nova.Versao}-instalador.exe");
                await Atualizacao.Baixar(cliente, url, nova.Somas, instalador);
                Andar("Instalando…");
                string reabrir = _janela == null ? "/REABRIRNABANDEJA" : "/REABRIR";
                Reiniciar(instalador, $"/VERYSILENT /SUPPRESSMSGBOXES /NORESTART {reabrir}");
            }
            else
            {
                string exe = Environment.ProcessPath!;
                await Atualizacao.Baixar(cliente, url, nova.Somas, exe + ".novo");
                Atualizacao.Trocar(exe, exe + ".novo");
                Reiniciar(exe, _janela == null ? "--tray" : "");
            }
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or IOException or InvalidDataException
                                      or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            _atualizando = false;
            Andar("Não consegui atualizar: " + e.Message);
        }
    }

    private void Andar(string texto)
    {
        AndamentoDaAtualizacao = texto;
        AtualizacaoMudou?.Invoke();
    }

    /// <summary>Solta a trava de instância única antes de chamar quem vai ocupar o lugar.</summary>
    private void Reiniciar(string programa, string argumentos)
    {
        SoltarInstancia();
        try { Process.Start(new ProcessStartInfo(programa, argumentos) { UseShellExecute = false })?.Dispose(); }
        catch { SouAPrimeira(); throw; }
        Shutdown();
    }
}

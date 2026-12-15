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

    /// <summary>Última resposta do servidor nesta abertura: se ele cair, vale a anterior; ao abrir sem ele, nada é travado.</summary>
    private Liberacao? _liberacao;

    /// <summary>Esta versão foi desativada pelo servidor e há outra para pôr no lugar.</summary>
    public bool Obrigatoria =>
#if DEBUG
        false; // quem desenvolve roda versões sem número e não pode ficar trancado
#else
        Atualizacao.Obrigatoria(Version.Parse(Versao), _liberacao?.Minima, Novidade?.Versao);
#endif

    /// <summary>O que mudou na versão encontrada, quando o dono do projeto escreveu.</summary>
    public string? NotasDaNovidade => Novidade != null && _liberacao?.Versao == Novidade.Versao ? _liberacao.Notas : null;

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
            await ProcurarSePassou(Atualizacao.Entre);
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
        _fimDoCanal.Cancel();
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
        // Versão desativada atualiza mesmo com "instalar sozinho" desligado; jogo e tarefa em andamento continuam valendo.
        if ((!Config.AtualizarSemAtrapalhar && !Obrigatoria) || !Config.UsarInternet || Novidade is not { } nova || !DaParaTrocar(nova)) return;
        if (_atualizando || _janela != null || _sobreposicao != null || _fechandoGrupo || MedindoGargalo || TestandoRede || IaPensando != null) return;
        if (!PodeTentar(nova)) return;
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
        (Config.TentouAtualizarPara, Config.TentouAtualizarEm) = (nova.Versao.ToString(), DateTime.Now);
        Config.Salvar();
        _bandeja?.Avisar($"Atualizando o Folga para {nova.Versao}",
            NotasDaNovidade is { } notas ? Curto(notas) : "Ele fecha e reabre sozinho.");
        await Atualizar();
    }

    private static string Curto(string texto) => texto.Length > 200 ? texto[..200] + "…" : texto;

    /// <summary>A brincadeira do botão do painel: para quem não desligou, e nunca por cima de jogo, tela cheia ou apresentação.</summary>
    private async Task TocarSeMandaram(long toque, TimeSpan idade, string? som)
    {
        long anterior = Config.UltimoToque;
        if (toque <= anterior) return;
        // Visto uma vez: tocando ou não (jogo, intervalo, falha), não volta depois.
        Config.UltimoToque = toque;
        try
        {
            Config.Salvar();
            if (!Brincadeira.DeveTocar(Config.SomDeBrincadeira, toque, anterior, idade, Config.TocouEm, DateTime.Now)) return;
            if (!await Task.Run(PodeFazerBarulho)) return;
            byte[]? wav = null;
            if (som != null)
            {
                if (await _publicacoes!.Som(som) is not { } baixado || (wav = Brincadeira.Preparar(baixado)) == null) return;
            }
            Config.TocouEm = DateTime.Now;
            Config.Salvar();
            _ = TocarBrincadeira(wav); // sem balão: a graça é não saber de onde veio
        }
        catch (Exception e) { Falhas.Registrar(e, "brincadeira", Contexto()); }
    }

    // Pela sessão de sons do sistema o Folga não entra no misturador de volume do Windows (com SoundPlayer, ficava lá até fechar).
    public static Task TocarBrincadeira(byte[]? wav = null) => Task.Run(() =>
    {
        PlaySound(wav ?? Brincadeira.Som(), 0, SomNaMemoria | SomSemPadrao | SomDoSistema); // só volta quando acaba
    });

    private const uint SomSemPadrao = 0x2, SomNaMemoria = 0x4, SomDoSistema = 0x00200000;

    [System.Runtime.InteropServices.DllImport("winmm.dll", EntryPoint = "PlaySoundW")]
    private static extern bool PlaySound(byte[] wav, nint modulo, uint opcoes);

    private bool PodeTentar(Novidade nova) =>
        Atualizacao.PodeTentar(Config.TentouAtualizarPara, Config.TentouAtualizarEm, nova.Versao, DateTime.Now, Obrigatoria);

    /// <summary>Sem isto, "atualizar" só abre a página da versão: não é coisa para fazer sozinho.</summary>
    private static bool DaParaTrocar(Novidade nova) =>
        SabeSeAtualizar && (Instalado ? nova.Instalador : nova.Portatil) != null && nova.Somas != null;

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
            if (liberada != null) _liberacao = liberada;
            if (liberada != null) await TocarSeMandaram(liberada.Toque, liberada.IdadeDoToque, liberada.Som);
            Novidade = liberada != null && liberada.Versao <= atual ? null
                : await _consulta.Procurar(cliente, atual, Config.ReceberTestes, teto: liberada?.Versao);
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
        string? notas = NotasDaNovidade;
        if (aoAbrir && Config.AtualizarAoAbrir && DaParaTrocar(nova) && PodeTentar(nova))
            await InstalarSozinho(nova);
        else if (_avisada != nova.Versao || Atualizacao.HoraDeProcurar(_avisadaEm, DateTime.Now, TimeSpan.FromHours(24)))
        {
            (_avisada, _avisadaEm) = (nova.Versao, DateTime.Now);
            _bandeja?.Avisar($"Folga {nova.Versao} disponível",
                Obrigatoria ? "Esta versão foi desativada. Clique para atualizar."
                : notas == null ? "Clique para abrir o painel e atualizar."
                : Curto(notas));
        }
        return $"Há uma versão nova: {nova.Versao}." + (notas == null ? "" : "\n" + notas);
    }

    public async Task Atualizar()
    {
        if (_atualizando || _fechandoGrupo || Novidade is not { } nova) return;
        if (!DaParaTrocar(nova))
        {
            // Sem como trocar com segurança: abre a página da versão, pelo Explorer (sem administrador).
            string explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
            Process.Start(new ProcessStartInfo(explorer, nova.Pagina) { UseShellExecute = false })?.Dispose();
            return;
        }

        string url = (Instalado ? nova.Instalador : nova.Portatil)!;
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
                await Atualizacao.Baixar(cliente, url, nova.Somas!, instalador);
                Andar("Instalando…");
                string reabrir = _janela == null ? "/REABRIRNABANDEJA" : "/REABRIR";
                Reiniciar(instalador, $"/VERYSILENT /SUPPRESSMSGBOXES /NORESTART {reabrir}");
            }
            else
            {
                string exe = Environment.ProcessPath!;
                await Atualizacao.Baixar(cliente, url, nova.Somas!, exe + ".novo");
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

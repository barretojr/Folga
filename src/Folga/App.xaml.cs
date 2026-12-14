using System.Diagnostics;
using System.Windows;
using System.Windows.Threading;
using Folga.Core;
using Microsoft.Win32;

namespace Folga;

/// <summary>Fica rodando na bandeja. A janela só existe enquanto está aberta, para gastar menos memória.</summary>
public partial class App : System.Windows.Application
{
    private const string NomeMutex = @"Local\Folga.Instancia";
    private const string NomeEvento = @"Local\Folga.Mostrar";
    private const string ChaveRun = @"Software\Microsoft\Windows\CurrentVersion\Run";

    private Mutex? _instancia;
    private EventWaitHandle? _mostrar;
    private RegisteredWaitHandle? _espera;
    private Bandeja? _bandeja;
    private Atalhos? _atalhos;
    private DispatcherTimer? _relogio;
    private MainWindow? _janela;
    private DateTime _ultimoAviso = DateTime.MinValue;
    private bool _avisado;
    private bool _fechandoGrupo;

    public Config Config { get; private set; } = new();
    private readonly HashSet<string> _funcionando = [];
    public bool AtalhoPainelOk => AtalhoFunciona("painel");
    public bool AtalhoGrupoOk => AtalhoFunciona("grupo");

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        CapturarErros();
        Config = Config.Carregar();

#if DEBUG
        if (e.Args is ["--capturar", var pasta]) { _ = new MainWindow(this).CapturarAsync(pasta); return; }
        if (e.Args is ["--reabrir", var saida]) { _ = TestarReaberturaAsync(saida); return; }
#endif

        if (e.Args is ["--ia", var acao, var pedido, var resposta])
        {
            _ = Task.Run(() => PonteDeIa.Atender(acao, pedido, resposta)).ContinueWith(_ => Dispatcher.Invoke(Shutdown));
            return;
        }

        if (e.Args is ["--mcp"])
        {
            _ = Task.Run(() => ServidorMcp.RodarNoConsole(Versao)).ContinueWith(_ => Dispatcher.Invoke(Shutdown));
            return;
        }

        // Chamado pelo instalador: só instala o driver dos sensores e sai.
        if (e.Args is ["--instalar-pawnio"])
        {
            _ = Task.Run(() => PawnIo.Instalar()).ContinueWith(t => Dispatcher.Invoke(() => Shutdown(t is { IsCompletedSuccessfully: true, Result: true } ? 0 : 1)));
            return;
        }

        if (e.Args is [var link, ..] && LinkDoApp.EhLink(link) && LinkDoApp.Codigo(link) is { } codigo) LinkDoApp.Deixar(codigo);

        if (!SouAPrimeira()) { Shutdown(); return; }

        // Sem config.json é a primeira abertura: o assistente aparece quando o painel abrir. Quem já usava o Folga (arquivo sem o campo) não é interrompido.
        if (!File.Exists(Core.Config.ArquivoPadrao))
        {
            Config.ConfiguracaoInicialFeita = false;
            Config.Salvar();
#if !DEBUG
            // Atualizar sozinho exige o Folga aberto: de fábrica ele abre com o Windows, na bandeja. O assistente mostra e deixa desligar.
            try { AbreComWindows = true; }
            catch (Exception erro) { Falhas.Registrar(erro, "abrir com o Windows", Contexto()); }
#endif
        }

        _bandeja = new Bandeja(MostrarPainel, () => _ = FecharGrupoAsync(avisar: true), Shutdown, () => _ = Atualizar());
        _atalhos = new Atalhos();
        RegistrarAtalhos();
        LigarApi();
        LigarRegistroDeFps();
        LigarTesteDeRede();
        LigarIa();
        LigarAjustesDeProcesso();
        LigarNuvem();

        _relogio = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };
        _relogio.Tick += (_, _) => Vigiar();
        _relogio.Start();
        Vigiar();

        if (!e.Args.Contains("--tray")) MostrarPainel();
        IniciarAtualizacao();
        _ = EntrarPeloLink();
        _ = AvisarDriverNovo();
        // Na primeira abertura o assistente já oferece o driver: dois convites seguidos seriam demais.
        if (!ConfiguracaoInicial.DeveAparecer(Config))
            _ = Dispatcher.InvokeAsync(() => OferecerPawnIo(e.Args.Contains("--tray")), DispatcherPriority.ApplicationIdle);
    }

    private bool SouAPrimeira()
    {
        try
        {
            _instancia = new Mutex(true, NomeMutex, out bool primeira);
            _mostrar = new EventWaitHandle(false, EventResetMode.AutoReset, NomeEvento);
            if (!primeira) { _mostrar.Set(); return false; }
            _espera = ThreadPool.RegisterWaitForSingleObject(
                _mostrar, (_, _) => Dispatcher.BeginInvoke(() => { MostrarPainel(); _ = EntrarPeloLink(); }), null, Timeout.Infinite, executeOnlyOnce: false);
            return true;
        }
        catch (UnauthorizedAccessException) { return false; } // já aberto como administrador
    }

    private void SoltarInstancia()
    {
        _espera?.Unregister(null);
        _mostrar?.Dispose();
        _instancia?.Dispose();
        (_espera, _mostrar, _instancia) = (null, null, null);
    }

    public void MostrarPainel()
    {
        if (_janela == null)
        {
            _janela = new MainWindow(this);
            _janela.Closed += (_, _) =>
            {
                _janela = null;
                if (!Config.AvisouBandeja)
                {
                    _bandeja?.Avisar("O Folga continua aqui", $"Reabra pelo ícone ou com {Config.AtalhoPainel}.");
                    Config.AvisouBandeja = true;
                    Config.Salvar();
                }
                // Depois que a janela some de vez, devolve ao Windows o que ela usava.
                Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, DevolverMemoria);
            };
        }
        _janela.Show();
        if (ConfiguracaoInicial.DeveAparecer(Config)) Dispatcher.BeginInvoke(AbrirConfiguracaoInicial, DispatcherPriority.ApplicationIdle);
        _ = ProcurarSePassou(EntreGatilhos);
        if (_janela.WindowState == WindowState.Minimized) _janela.WindowState = WindowState.Normal;
        _janela.Activate();
    }

    private static void DevolverMemoria()
    {
        GC.Collect(2, GCCollectionMode.Aggressive, blocking: true, compacting: true);
        GC.WaitForPendingFinalizers();
        GC.Collect(2, GCCollectionMode.Aggressive, blocking: true, compacting: true);
    }

    public void RegistrarAtalhos()
    {
        if (_atalhos == null) return;
        _atalhos.Limpar();
        _funcionando.Clear();
        foreach (var (id, acao) in new (string, Action)[]
        {
            ("painel", MostrarPainel), ("grupo", () => _ = FecharGrupoAsync(avisar: true)),
            ("monitor", AlternarMonitor), ("gravar", AlternarGravacao),
        })
            if (_atalhos.Registrar(AtalhosDoApp.Acoes.First(x => x.Id == id).Ler(Config), acao)) _funcionando.Add(id);
    }

    public bool AtalhoFunciona(string id) => _funcionando.Contains(id);

    public void PausarAtalhos() => _atalhos?.Limpar();

    /// <summary>Fecha os apps do grupo e devolve o resumo do que aconteceu de verdade.</summary>
    public async Task<string> FecharGrupoAsync(bool avisar, string poupar = "")
    {
        if (_fechandoGrupo) return "Já estou fechando o grupo.";
        _fechandoGrupo = true;
        try
        {
            var grupo = Config.Grupo.ToHashSet(StringComparer.OrdinalIgnoreCase);
            var antes = Memoria.Ler();
            var resultados = await Task.Run(async () =>
            {
                var abertos = Agrupador.Agrupar().Apps
                    .Where(a => grupo.Contains(a.Chave) && (poupar.Length == 0 || a.Loja?.Nome != poupar)).ToList();
                return await Task.WhenAll(abertos.Select(a =>
                    Fechador.FecharAsync(a, Fechador.ModoDoGrupo(a), TimeSpan.FromSeconds(8))));
            });

            string resumo;
            if (grupo.Count == 0) resumo = "O grupo está vazio. Marque na aba Memória os apps que ele deve fechar.";
            else if (resultados.Length == 0) resumo = "Nada do grupo está aberto.";
            else
            {
                var linhas = new List<string>();
                var fechados = resultados.Where(r => r.Desfecho == Desfecho.Fechado).Select(r => r.Nome).ToList();
                if (fechados.Count > 0) linhas.Add("Fechados: " + string.Join(", ", fechados) + ".");
                foreach (var r in resultados.Where(r => r.Desfecho != Desfecho.Fechado))
                    linhas.Add($"{r.Nome} ficou aberto: {r.Motivo}.");
                linhas.Add($"RAM disponível: {Formato.Bytes(antes.Disponivel)} → {Formato.Bytes(Memoria.Ler().Disponivel)}.");
                resumo = string.Join("\n", linhas);
            }
            if (avisar) _bandeja?.Avisar("Grupo", resumo);
            return resumo;
        }
        catch (Exception e)
        {
            string erro = "Não consegui fechar o grupo: " + e.Message;
            if (avisar) _bandeja?.Avisar("Grupo", erro);
            return erro;
        }
        finally { _fechandoGrupo = false; }
    }

    private void Vigiar()
    {
        var m = Memoria.Ler();
        _bandeja?.Atualizar(m);

        // Avisa ao passar de 90% e só volta a avisar depois de baixar de 85%.
        double pior = Math.Max(m.FracaoUso, m.FracaoReservada);
        if (pior < 0.85) _avisado = false;
        if (!Config.AvisarMemoria || pior < 0.90 || _avisado || DateTime.Now - _ultimoAviso < TimeSpan.FromMinutes(10)) return;
        (_avisado, _ultimoAviso) = (true, DateTime.Now);
        var maior = Agrupador.Agrupar().Apps.FirstOrDefault();
        _bandeja?.Avisar("Memória quase cheia",
            $"Em uso {m.FracaoUso:P0}, reservada {m.FracaoReservada:P0}." +
            (maior == null ? "" : $" Maior: {maior.Nome} ({Formato.Bytes(maior.Privada)})."));
    }

    // ----- abrir com o Windows / administrador -----

    private static string ComandoInicio => $"\"{Environment.ProcessPath}\" --tray";

    public static string Versao => typeof(App).Assembly.GetName().Version?.ToString(3) ?? "";

    /// <summary>Instalado em Arquivos de Programas e rodando como administrador.</summary>
    public static bool Instalado =>
        Environment.IsPrivilegedProcess && Environment.ProcessPath is { } exe &&
        Core.Protecao.Dentro(exe, Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles));

    public static bool AbreComWindows
    {
        get
        {
            if (Instalado) return TarefaDeInicio.Existe(Environment.ProcessPath!);
            using var k = Registry.CurrentUser.OpenSubKey(ChaveRun);
            return ComandoInicio.Equals(k?.GetValue("Folga") as string, StringComparison.OrdinalIgnoreCase);
        }
        set
        {
            if (Instalado)
            {
                if (value) TarefaDeInicio.Criar(Environment.ProcessPath!);
                else TarefaDeInicio.Remover();
                return;
            }
            using var k = Registry.CurrentUser.CreateSubKey(ChaveRun);
            if (value) k.SetValue("Folga", ComandoInicio);
            else k.DeleteValue("Folga", throwOnMissingValue: false);
        }
    }

    public void ReabrirComoAdministrador()
    {
        SoltarInstancia();
        try
        {
            Process.Start(new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = true, Verb = "runas" })?.Dispose();
            Shutdown();
        }
        catch (System.ComponentModel.Win32Exception) { SouAPrimeira(); } // a pessoa cancelou o pedido do Windows
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _sobreposicao?.Close();
        _relogio?.Stop();
        PararDeProcurar();
        if (Config.EnviarTelemetria) Config.Salvar(); // as telas abertas ainda não enviadas
        DesligarServicos();
        _atalhos?.Dispose();
        _bandeja?.Dispose();
        SoltarInstancia();
        base.OnExit(e);
    }
}

using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;

namespace Folga;

public partial class MainWindow : Window
{
    private readonly App _app;
    private readonly DispatcherTimer _relogio = new() { Interval = TimeSpan.FromSeconds(3) };

    public MainWindow(App app)
    {
        _app = app;
        InitializeComponent();
        IniciarMemoria();
        IniciarAjustes();
        MostrarConta();
        _app.AtualizacaoMudou += MostrarNovidade;
        _app.AtualizacaoMudou += MostrarFalha;
        MostrarNovidade();
        MostrarFalha();

        StateChanged += (_, _) => AjustarMoldura();
        SourceInitialized += (_, _) =>
        {
            int escuro = 1; // borda e menu da janela escuros
            DwmSetWindowAttribute(new WindowInteropHelper(this).Handle, 20, ref escuro, sizeof(int));
        };
        _relogio.Tick += async (_, _) => await AtualizarMemoriaAsync();
        _relogio.Start();
        Loaded += async (_, _) =>
        {
            if (AbaPainel.IsChecked == true) PagPainel.Mostrar(_app);
            await AtualizarMemoriaAsync();
        };
        Closed += (_, _) =>
        {
            _relogio.Stop();
            _app.AtualizacaoMudou -= MostrarNovidade;
            _app.AtualizacaoMudou -= MostrarFalha;
            _ctsLimpeza?.Cancel();
            _ctsEspaco?.Cancel();
            // Solta as listas grandes mesmo que algo ainda segure a janela.
            ListaRegras.ItemsSource = null;
            ListaEspaco.ItemsSource = null;
            ListaApps.ItemsSource = null;
            (_regras, _analise, _atual) = ([], null, null);
        };
    }

    private void Minimizar_Click(object sender, RoutedEventArgs e) => SystemCommands.MinimizeWindow(this);

    private void Maximizar_Click(object sender, RoutedEventArgs e)
    {
        if (WindowState == WindowState.Maximized) SystemCommands.RestoreWindow(this);
        else SystemCommands.MaximizeWindow(this);
    }

    private void Fechar_Click(object sender, RoutedEventArgs e) => Close();

    private void AjustarMoldura()
    {
        bool cheia = WindowState == WindowState.Maximized;
        // Maximizada, o Windows empurra a janela para fora da tela pela largura da borda; os 4 a mais são a borda extra.
        var borda = SystemParameters.WindowResizeBorderThickness;
        Moldura.Margin = cheia ? new Thickness(borda.Left + 4, borda.Top + 4, borda.Right + 4, borda.Bottom + 4) : default;
        BtnMaximizar.Content = cheia ? "" : "";
        BtnMaximizar.ToolTip = cheia ? "Restaurar" : "Maximizar";
        System.Windows.Automation.AutomationProperties.SetName(BtnMaximizar, (string)BtnMaximizar.ToolTip);
    }

    private void Aba_Checked(object sender, RoutedEventArgs e)
    {
        if (!IsInitialized || PagAjustes == null) return;
        Core.Telemetria.Contar(_app.Config, ((FrameworkElement)sender).Name["Aba".Length..]);
        PagPainel.Visibility = Ver(AbaPainel);
        PagDiagnostico.Visibility = Ver(AbaDiagnostico);
        PagMemoria.Visibility = Ver(AbaMemoria);
        PagLimpeza.Visibility = Ver(AbaLimpeza);
        PagEspaco.Visibility = Ver(AbaEspaco);
        PagInicio.Visibility = Ver(AbaInicio);
        PagAjustes.Visibility = Ver(AbaAjustes);
        PagConta.Visibility = Ver(AbaConta);
        PagSensores.Visibility = Ver(AbaSensores);
        PagJogos.Visibility = Ver(AbaJogos);
        PagOtimizar.Visibility = Ver(AbaOtimizar);
        PagRede.Visibility = Ver(AbaRede);
        PagIa.Visibility = Ver(AbaAssistente);
        PagApps.Visibility = Ver(AbaApps);
        PagMeuPc.Visibility = Ver(AbaMeuPc);
        PagFerramentas.Visibility = Ver(AbaFerramentas);

        if (sender == AbaPainel) PagPainel.Mostrar(_app);
        if (sender == AbaDiagnostico) PagDiagnostico.Mostrar(_app, IrPara);
        if (sender == AbaFerramentas) PagFerramentas.Mostrar();
        if (sender == AbaApps) PagApps.Mostrar();
        if (sender == AbaMeuPc) PagMeuPc.Mostrar();

        if (sender == AbaSensores) PagSensores.Mostrar(_app);
        if (sender == AbaJogos) PagJogos.Mostrar(_app);
        if (sender == AbaOtimizar) PagOtimizar.Mostrar(_app);
        if (sender == AbaRede) PagRede.Mostrar(_app);
        if (sender == AbaAssistente) PagIa.Mostrar(_app, IrPara, Abas());

        if (sender == AbaLimpeza) MostrarHistorico();
        if (sender == AbaEspaco) MostrarUnidades();
        if (sender == AbaInicio) MostrarInicializacao();
        if (sender == AbaAjustes) MostrarAjustes();
        if (sender == AbaConta) MostrarConta();

        static Visibility Ver(System.Windows.Controls.RadioButton aba) =>
            aba.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>Nome na barra lateral e o sufixo do botão (Aba…), para a resposta da IA virar atalho.</summary>
    private IEnumerable<(string Nome, string Aba)> Abas() =>
        new[] { AbaPainel, AbaDiagnostico, AbaMeuPc, AbaMemoria, AbaSensores, AbaJogos, AbaLimpeza, AbaEspaco, AbaOtimizar, AbaRede, AbaApps, AbaFerramentas, AbaInicio, AbaAjustes }
            .Select(b => ((string)b.Content, b.Name["Aba".Length..]));

    private void IrPara(string aba)
    {
        if (FindName("Aba" + aba) is System.Windows.Controls.RadioButton botao) botao.IsChecked = true;
    }

    internal void PerguntarIa(string foco, string extra, string? titulo)
    {
        AbaAssistente.IsChecked = true;
        if (_app.Config.IaLigada) _ = _app.PerguntarIaAsync(Core.RelatorioParaIa.FocoDe(foco), extra, titulo);
    }

    private void Perfil_Click(object sender, RoutedEventArgs e) => AbrirNoNavegador("https://github.com/barretojr");

    private void Repositorio_Click(object sender, RoutedEventArgs e) => AbrirNoNavegador("https://github.com/barretojr/Folga");

    /// <summary>Pelo Explorer, para o navegador não herdar a permissão de administrador.</summary>
    private static void AbrirNoNavegador(string endereco)
    {
        string explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
        Process.Start(new ProcessStartInfo(explorer, endereco) { UseShellExecute = false })?.Dispose();
    }

    private bool Confirmar(string titulo, string texto, string sim) => Dialogo.Perguntar(this, titulo, texto, sim);

    private static T? ItemDe<T>(object sender) where T : class => (sender as FrameworkElement)?.DataContext as T;

    private static void AbrirNoExplorer(string caminho)
    {
        // Pasta abre; arquivo aparece selecionado.
        string args = Directory.Exists(caminho) ? $"\"{caminho}\"" : $"/select,\"{caminho}\"";
        // Caminho completo: nunca um "explorer.exe" que esteja na pasta atual.
        string explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
        Process.Start(new ProcessStartInfo(explorer, args) { UseShellExecute = false })?.Dispose();
    }

    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr h, int atributo, ref int valor, int tamanho);
}

public abstract class Notifica : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected bool Mudar<T>(ref T campo, T valor, [CallerMemberName] string? nome = null)
    {
        if (EqualityComparer<T>.Default.Equals(campo, valor)) return false;
        campo = valor;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nome));
        return true;
    }
}

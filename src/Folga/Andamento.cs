using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace Folga;

/// <summary>
/// Janela de uma tarefa demorada: porcentagem, passo atual, tempo gasto e previsão. A previsão vem do ritmo
/// da própria tarefa, então só aparece depois que ela anda um pouco.
/// </summary>
public sealed class Andamento : Window
{
    private readonly System.Windows.Controls.ProgressBar _barra;
    private readonly TextBlock _porcento = new() { FontSize = 34, FontWeight = FontWeights.SemiBold };
    private readonly TextBlock _tempo;
    private readonly TextBlock _atual;
    private readonly StackPanel _passos = new();
    private readonly System.Windows.Controls.Button _botao;
    private readonly Stopwatch _relogio = Stopwatch.StartNew();
    private readonly DispatcherTimer _pulso = new() { Interval = TimeSpan.FromMilliseconds(200) };
    private readonly CancellationTokenSource _cancelar = new();
    private readonly bool _donoAtivo;
    private bool _terminou;

    public CancellationToken Cancelamento => _cancelar.Token;

    /// <summary>Lido cinco vezes por segundo: fração feita (0 a 1) e o que está sendo feito.</summary>
    public Func<(double Fracao, string Atual)>? Ler { get; set; }

    public Andamento(Window dono, string titulo)
    {
        Style E(string chave) => (Style)System.Windows.Application.Current.FindResource(chave);
        System.Windows.Media.Brush C(string chave) => (System.Windows.Media.Brush)System.Windows.Application.Current.FindResource(chave);

        Owner = dono;
        Title = "Folga";
        Width = 520;
        SizeToContent = SizeToContent.Height;
        (WindowStyle, AllowsTransparency, ResizeMode, ShowInTaskbar) = (WindowStyle.None, true, ResizeMode.NoResize, false);
        Background = System.Windows.Media.Brushes.Transparent;
        FontFamily = (System.Windows.Media.FontFamily)System.Windows.Application.Current.FindResource("Texto");
        Foreground = C("Fg");
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        _barra = new System.Windows.Controls.ProgressBar { Style = E("Barra"), Height = 6, Margin = new Thickness(0, 6, 0, 8) };
        _tempo = new TextBlock { Style = E("Apagado") };
        _atual = new TextBlock { Style = E("Apagado"), Margin = new Thickness(0, 2, 0, 0) };
        _botao = new System.Windows.Controls.Button
        {
            Content = "Cancelar", Style = E("Botao"), HorizontalAlignment = System.Windows.HorizontalAlignment.Right, Margin = new Thickness(0, 16, 0, 0),
        };
        _botao.Click += (_, _) =>
        {
            if (_terminou) { Close(); return; }
            _cancelar.Cancel();
            _botao.IsEnabled = false;
            _atual.Text = "Parando depois do passo atual…";
        };

        var corpo = new StackPanel();
        corpo.Children.Add(new TextBlock { Text = titulo, Style = E("Titulo") });
        corpo.Children.Add(_porcento);
        corpo.Children.Add(_barra);
        corpo.Children.Add(_tempo);
        corpo.Children.Add(_atual);
        corpo.Children.Add(new ScrollViewer
        {
            Content = _passos, MaxHeight = 300, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Margin = new Thickness(0, 10, 0, 0),
        });
        corpo.Children.Add(_botao);
        var moldura = new Border
        {
            Background = C("Card"), BorderBrush = C("LineStrong"), BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10), Padding = new Thickness(24), Child = corpo,
        };
        moldura.MouseLeftButtonDown += (_, e) => { if (e.ButtonState == MouseButtonState.Pressed) DragMove(); };
        Content = moldura;

        // Enquanto a tarefa roda, o painel atrás não aceita cliques.
        _donoAtivo = dono.IsEnabled;
        dono.IsEnabled = false;
        _pulso.Tick += (_, _) => Pulsar();
        _pulso.Start();
        // Alt+F4 no meio só pede para parar: fechar a janela deixaria a tarefa rodando sem aviso.
        Closing += (_, e) => { if (!_terminou) { e.Cancel = true; _cancelar.Cancel(); } };
        Closed += (_, _) => { _pulso.Stop(); dono.IsEnabled = _donoAtivo; dono.Activate(); };
    }

    /// <summary>Uma linha na lista de passos; devolve o texto da situação para ir atualizando.</summary>
    public TextBlock Passo(string nome)
    {
        var situacao = new TextBlock { Text = "na fila", Style = (Style)System.Windows.Application.Current.FindResource("Apagado") };
        var linha = new DockPanel { Margin = new Thickness(0, 3, 8, 3) };
        DockPanel.SetDock(situacao, Dock.Right);
        linha.Children.Add(situacao);
        linha.Children.Add(new TextBlock { Text = nome, FontSize = 12.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 10, 0) });
        _passos.Children.Add(linha);
        return situacao;
    }

    private void Pulsar()
    {
        if (Ler == null || _terminou) return;
        var (fracao, atual) = Ler();
        fracao = Math.Clamp(fracao, 0, 1);
        _barra.Value = fracao;
        _porcento.Text = $"{fracao * 100:0}%";
        if (!_cancelar.IsCancellationRequested) _atual.Text = atual;
        var gasto = _relogio.Elapsed;
        string previsao = gasto.TotalSeconds < 1.5 || fracao < 0.02
            ? "calculando quanto falta…"
            : $"faltam cerca de {Duracao(TimeSpan.FromSeconds(gasto.TotalSeconds * (1 - fracao) / fracao))}";
        _tempo.Text = $"{Duracao(gasto)} até agora · {previsao}";
    }

    public void Terminar(string resumo)
    {
        _terminou = true;
        _pulso.Stop();
        if (!_cancelar.IsCancellationRequested) { _barra.Value = 1; _porcento.Text = "100%"; }
        _tempo.Text = $"Levou {Duracao(_relogio.Elapsed)}.";
        _atual.Text = resumo;
        _atual.Foreground = (System.Windows.Media.Brush)System.Windows.Application.Current.FindResource("Fg");
        _botao.Content = "Fechar";
        _botao.IsEnabled = true;
        _botao.Focus();
    }

    public static string Duracao(TimeSpan t) =>
        t.TotalSeconds < 1 ? "menos de 1 s" : t.TotalSeconds < 60 ? $"{t.TotalSeconds:0} s" : $"{(int)t.TotalMinutes} min {t.Seconds} s";
}

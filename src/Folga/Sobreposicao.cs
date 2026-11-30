// Janela de quadros por cima do jogo, inspirada no overlay do ResetExplode (MIT, © Gustavo). Não injeta nada.
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Folga.Core;

namespace Folga;

/// <summary>Mostra FPS, 1% low, tempo de quadro e o gráfico. O mouse passa direto por ela.</summary>
public sealed class Sobreposicao : Window
{
    private const int GraficoLargura = 180, GraficoAltura = 36;
    private readonly DispatcherTimer _relogio = new() { Interval = TimeSpan.FromMilliseconds(500) };
    private readonly TextBlock _fps = new() { FontSize = 26, FontWeight = FontWeights.SemiBold };
    private readonly TextBlock _detalhe = new() { FontSize = 11 };
    private readonly Polyline _grafico = new() { StrokeThickness = 1 };
    private readonly App _app;
    private bool _lendo;

    public Sobreposicao(App app)
    {
        _app = app;
        (WindowStyle, AllowsTransparency, ResizeMode) = (WindowStyle.None, true, ResizeMode.NoResize);
        (Background, ShowInTaskbar, ShowActivated, Topmost) = (System.Windows.Media.Brushes.Transparent, false, false, true);
        SizeToContent = SizeToContent.WidthAndHeight;
        (Left, Top) = (12, 12);

        var verde = (System.Windows.Media.Brush)System.Windows.Application.Current.FindResource("Destaque");
        var claro = (System.Windows.Media.Brush)System.Windows.Application.Current.FindResource("Fg");
        _fps.Foreground = _grafico.Stroke = verde;
        _detalhe.Foreground = claro;

        var conteudo = new StackPanel { Width = GraficoLargura };
        conteudo.Children.Add(_fps);
        conteudo.Children.Add(_detalhe);
        conteudo.Children.Add(new Canvas { Width = GraficoLargura, Height = GraficoAltura, Margin = new Thickness(0, 6, 0, 0), Children = { _grafico } });
        Content = new Border
        {
            Child = conteudo, Padding = new Thickness(10, 6, 10, 8), CornerRadius = new CornerRadius(6),
            Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(215, 15, 17, 16)),
        };

        _relogio.Tick += async (_, _) => await Atualizar();
        SourceInitialized += (_, _) =>
        {
            var janela = new WindowInteropHelper(this).Handle;
            // Transparente ao mouse, fora do Alt+Tab e sem tirar o foco do jogo.
            SetWindowLong(janela, -20, GetWindowLong(janela, -20) | 0x20 | 0x80000 | 0x80 | 0x08000000);
        };
        Loaded += async (_, _) => { _relogio.Start(); await Atualizar(); };
        Closed += (_, _) => _relogio.Stop();
    }

    private async Task Atualizar()
    {
        if (_lendo) return;
        _lendo = true;
        try
        {
            if (!Environment.IsPrivilegedProcess)
            {
                (_fps.Text, _detalhe.Text) = ("--", "FPS só como administrador");
                return;
            }
            var (q, r) = await Task.Run(() => (_app.Quadros.PrimeiroPlano(), _app.Sensores.Ler().Resumo));
            string temperaturas = $"CPU {(r.CpuTemp is { } c ? $"{c:0}°" : "--")} · GPU {(r.GpuTemp is { } g ? $"{g:0}°" : "--")}";
            _fps.Text = q == null ? "-- FPS" : $"{q.Atual:0} FPS";
            _detalhe.Text = (q == null ? "sem jogo em primeiro plano" : $"1% {q.Baixo1:0} · {q.QuadroMs:0.0} ms") + "\n" + temperaturas;
            Desenhar(q?.Tempos ?? []);
        }
        catch (Exception e) { _detalhe.Text = "Não consegui ler: " + e.Message; }
        finally { _lendo = false; }
    }

    private void Desenhar(IReadOnlyList<double> tempos)
    {
        var pontos = new PointCollection();
        var ultimos = tempos.TakeLast(GraficoLargura).ToList();
        // O teto acompanha o pior quadro, para um engasgo aparecer como pico.
        double teto = Math.Max(16.7, ultimos.DefaultIfEmpty(0).Max());
        for (int i = 0; i < ultimos.Count; i++)
            pontos.Add(new System.Windows.Point(i, GraficoAltura - ultimos[i] / teto * (GraficoAltura - 1)));
        _grafico.Points = pontos;
    }

    [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr janela, int indice);
    [DllImport("user32.dll")] private static extern int SetWindowLong(IntPtr janela, int indice, int valor);
}

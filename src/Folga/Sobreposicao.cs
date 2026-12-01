using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Folga.Core;

namespace Folga;

public sealed class Sobreposicao : Window
{
    private const int Largura = 210, GraficoAltura = 36;
    private readonly DispatcherTimer _relogio = new() { Interval = TimeSpan.FromMilliseconds(500) };
    private readonly ContaDaSessao _sessao = new();
    private readonly TextBlock _fps = new() { FontSize = 26, FontWeight = FontWeights.SemiBold };
    private readonly Grid _linhas = new();
    private readonly TextBlock _aviso = new() { FontSize = 11, TextWrapping = TextWrapping.Wrap };
    private readonly Polyline _grafico = new() { StrokeThickness = 1 };
    private readonly Canvas _tela = new() { Width = Largura, Height = GraficoAltura, Margin = new Thickness(0, 6, 0, 0) };
    private readonly TextBlock _linha = new() { FontSize = 13 };
    private readonly StackPanel _painel = new() { Width = Largura };
    private readonly Border _fundo;
    private readonly App _app;
    private bool _lendo;

    public Sobreposicao(App app)
    {
        _app = app;
        (WindowStyle, AllowsTransparency, ResizeMode) = (WindowStyle.None, true, ResizeMode.NoResize);
        (Background, ShowInTaskbar, ShowActivated, Topmost) = (System.Windows.Media.Brushes.Transparent, false, false, true);
        SizeToContent = SizeToContent.WidthAndHeight;
        (Left, Top) = (12, 12);

        _fps.Foreground = _grafico.Stroke = Cor("Destaque");
        _aviso.Foreground = Cor("Fg");
        _linhas.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _linhas.ColumnDefinitions.Add(new ColumnDefinition());

        _linha.Foreground = Cor("Fg");
        _painel.Children.Add(_fps);
        _painel.Children.Add(_linhas);
        _tela.Children.Add(_grafico);
        _painel.Children.Add(_tela);
        _painel.Children.Add(_aviso);
        var conteudo = new StackPanel();
        conteudo.Children.Add(_painel);
        conteudo.Children.Add(_linha);
        Content = _fundo = new Border { Child = conteudo, CornerRadius = new CornerRadius(6) };

        _relogio.Tick += async (_, _) => await Atualizar();
        SourceInitialized += (_, _) =>
        {
            var janela = new WindowInteropHelper(this).Handle;
            SetWindowLong(janela, -20, GetWindowLong(janela, -20) | 0x20 | 0x80000 | 0x80 | 0x08000000);
        };
        Loaded += async (_, _) => { _relogio.Start(); await Atualizar(); };
        Closed += (_, _) => _relogio.Stop();
    }

    private static System.Windows.Media.Brush Cor(string chave) => (System.Windows.Media.Brush)System.Windows.Application.Current.FindResource(chave);

    internal async Task Atualizar()
    {
        if (_lendo) return;
        _lendo = true;
        try
        {
            var itens = _app.Config.ItensDoOverlay;
            bool admin = Environment.IsPrivilegedProcess;
            var (q, r) = await Task.Run(() => (admin ? _app.Quadros.PrimeiroPlano() : null, _app.Sensores.Ler().Resumo));
            if (q != null) _sessao.Adicionar(q.Processo, q.Atual, DateTime.Now);
            int formato = Math.Clamp(_app.Config.FormatoDoOverlay, 0, Overlay.Formatos.Length - 1);
            _painel.Visibility = formato == 0 ? Visibility.Visible : Visibility.Collapsed;
            _linha.Visibility = formato == 0 ? Visibility.Collapsed : Visibility.Visible;
            if (formato == 0) Mostrar(itens, q, r);
            else Resumir(itens, q, r, soFps: formato == 2);
            int fundo = Math.Clamp(_app.Config.OpacidadeDoOverlay, 0, 100);
            _fundo.Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb((byte)(fundo * 255 / 100), 15, 17, 16));
            _fundo.Padding = formato == 0 ? new Thickness(10, 6, 10, 8) : new Thickness(8, 2, 8, 3);
            ((UIElement)_fundo.Child).Effect = fundo >= 40 ? null
                : new System.Windows.Media.Effects.DropShadowEffect { ShadowDepth = 1, BlurRadius = 3, Color = Colors.Black, Opacity = 1 };
            double escala = Overlay.Escala(_app.Config.TamanhoDoOverlay);
            _fundo.LayoutTransform = new ScaleTransform(escala, escala);
            Posicionar();
        }
        catch (Exception e) { _aviso.Text = _linha.Text = "Não consegui ler: " + e.Message; }
        finally { _lendo = false; }
    }

    private void Resumir(IReadOnlyList<string> itens, Fps? q, Resumo r, bool soFps)
    {
        static string N(float? v, string unidade) => v is { } x ? $"{x:0}{unidade}" : "";
        _linha.Inlines.Clear();
        if (_app.Gravando) _linha.Inlines.Add(new System.Windows.Documents.Run("● ") { Foreground = Cor("Aviso") });
        if (soFps || itens.Contains("fps"))
        {
            _linha.Inlines.Add(new System.Windows.Documents.Run(q == null ? "--" : $"{q.Atual:0}")
            {
                Foreground = Cor("Destaque"), FontSize = soFps ? 20 : 15, FontWeight = FontWeights.SemiBold,
            });
            _linha.Inlines.Add(new System.Windows.Documents.Run(" FPS") { Foreground = Cor("Muted"), FontSize = 10 });
        }
        if (soFps) return;

        var partes = new List<string>();
        void Grupo(string nome, params (string Id, string Valor)[] valores)
        {
            var quero = valores.Where(v => itens.Contains(v.Id) && v.Valor.Length > 0).Select(v => v.Valor).ToList();
            if (quero.Count > 0) partes.Add((nome.Length > 0 ? nome + " " : "") + string.Join(" ", quero));
        }
        Grupo("méd", ("media", q == null ? "" : $"{_sessao.Media:0}"));
        Grupo("1%", ("baixo1", q == null ? "" : $"{q.Baixo1:0}"));
        Grupo("", ("quadro", q == null ? "" : $"{q.QuadroMs:0.0} ms"));
        Grupo("CPU", ("cpu", N(r.CpuUso, "%")), ("cpu-temp", N(r.CpuTemp, "°")), ("cpu-watts", N(r.CpuWatts, "W")), ("cpu-mhz", N(r.CpuMhz, "MHz")));
        Grupo("GPU", ("gpu", N(r.GpuUso, "%")), ("gpu-temp", N(r.GpuTemp, "°")), ("gpu-watts", N(r.GpuWatts, "W")), ("gpu-mhz", N(r.GpuMhz, "MHz")));
        Grupo("VRAM", ("vram", r.VramUsadaMb is { } u ? $"{u / 1024:0.0}G" : ""));
        if (itens.Contains("ram")) Grupo("RAM", ("ram", $"{Memoria.Ler().FracaoUso * 100:0}%"));
        Grupo("FAN", ("fan", N(r.FanRpm, "")));
        Grupo("", ("relogio", DateTime.Now.ToString("HH:mm")));
        foreach (var parte in partes) _linha.Inlines.Add(new System.Windows.Documents.Run("   " + parte));
    }

    private void Mostrar(IReadOnlyList<string> itens, Fps? q, Resumo r)
    {
        bool Quer(string id) => itens.Contains(id);
        static string N(float? v, string unidade) => v is { } x ? $"{x:0}{unidade}" : "--";
        string F(double v) => q == null ? "--" : $"{v:0}";

        _fps.Visibility = Quer("fps") ? Visibility.Visible : Visibility.Collapsed;
        _fps.Text = q == null ? "-- FPS" : $"{q.Atual:0} FPS";

        var linhas = new List<(string Nome, string Valor)>();
        void Linha(string nome, params (string Id, string Valor)[] partes)
        {
            var valores = partes.Where(p => Quer(p.Id)).Select(p => p.Valor).ToList();
            if (valores.Count > 0) linhas.Add((nome, string.Join("  ", valores)));
        }
        Linha("Médio", ("media", F(_sessao.Media)));
        Linha("1% low", ("baixo1", F(q?.Baixo1 ?? 0)));
        Linha("Mín / máx", ("minimo", F(_sessao.Minimo)), ("maximo", F(_sessao.Maximo)));
        Linha("Quadro", ("quadro", q == null ? "--" : $"{q.QuadroMs:0.0} ms"));
        Linha("CPU", ("cpu", N(r.CpuUso, "%")), ("cpu-temp", N(r.CpuTemp, "°")), ("cpu-watts", N(r.CpuWatts, " W")), ("cpu-mhz", N(r.CpuMhz, " MHz")));
        Linha("GPU", ("gpu", N(r.GpuUso, "%")), ("gpu-temp", N(r.GpuTemp, "°")), ("gpu-watts", N(r.GpuWatts, " W")), ("gpu-mhz", N(r.GpuMhz, " MHz")));
        Linha("VRAM", ("vram", r.VramUsadaMb is { } u ? $"{u / 1024:0.0} GB" : "--"));
        if (Quer("ram"))
        {
            var m = Memoria.Ler();
            Linha("RAM", ("ram", $"{m.FracaoUso * 100:0}%  {Formato.Bytes(m.EmUso)}"));
        }
        Linha("Ventoinha", ("fan", N(r.FanRpm, " RPM")));
        Linha("Rede", ("rede", $"↓{(r.RedeDesce ?? 0) / 1048576:0.0} ↑{(r.RedeSobe ?? 0) / 1048576:0.0} MB/s"));
        Linha("Jogando há", ("tempo", q == null ? "--" : $"{(int)_sessao.Duracao.TotalMinutes:00}:{_sessao.Duracao.Seconds:00}"));
        Linha("Hora", ("relogio", DateTime.Now.ToString("HH:mm")));

        _linhas.Children.Clear();
        _linhas.RowDefinitions.Clear();
        for (int i = 0; i < linhas.Count; i++)
        {
            _linhas.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var nome = new TextBlock { Text = linhas[i].Nome, FontSize = 11, Foreground = Cor("Muted"), Margin = new Thickness(0, 0, 10, 0) };
            var valor = new TextBlock { Text = linhas[i].Valor, FontSize = 11, Foreground = Cor("Fg"), TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Right };
            Grid.SetRow(nome, i);
            Grid.SetRow(valor, i);
            Grid.SetColumn(valor, 1);
            _linhas.Children.Add(nome);
            _linhas.Children.Add(valor);
        }

        var avisos = new List<string>();
        if (!Environment.IsPrivilegedProcess) avisos.Add("FPS só como administrador");
        else if (q == null) avisos.Add(_app.Quadros.Falha ?? "sem jogo em primeiro plano");
        if (_app.Gravando) avisos.Add($"● gravando {_app.AmostrasDoGargalo.Count / 60:00}:{_app.AmostrasDoGargalo.Count % 60:00}");
        _aviso.Text = string.Join("\n", avisos);
        _aviso.Visibility = avisos.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

        _tela.Visibility = Quer("grafico") ? Visibility.Visible : Visibility.Collapsed;
        Desenhar(q?.Tempos ?? []);
    }

    private void Posicionar()
    {
        UpdateLayout();
        (Left, Top) = Overlay.Posicao(_app.Config.CantoDoOverlay, SystemParameters.PrimaryScreenWidth, SystemParameters.PrimaryScreenHeight,
            ActualWidth, ActualHeight, _app.Config.FormatoDoOverlay == 0 ? 12 : 4);
    }

    private void Desenhar(IReadOnlyList<double> tempos)
    {
        var pontos = new PointCollection();
        var ultimos = tempos.TakeLast(Largura).ToList();
        double teto = Math.Max(16.7, ultimos.DefaultIfEmpty(0).Max());
        for (int i = 0; i < ultimos.Count; i++)
            pontos.Add(new System.Windows.Point(i, GraficoAltura - ultimos[i] / teto * (GraficoAltura - 1)));
        _grafico.Points = pontos;
    }

    [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr janela, int indice);
    [DllImport("user32.dll")] private static extern int SetWindowLong(IntPtr janela, int indice, int valor);
}

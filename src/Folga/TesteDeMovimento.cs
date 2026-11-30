using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Folga.Core;
using Brush = System.Windows.Media.Brush;
using Color = System.Windows.Media.Color;
using ComboBox = System.Windows.Controls.ComboBox;
using Orientation = System.Windows.Controls.Orientation;
using Point = System.Windows.Point;

namespace Folga;

public sealed class TesteDeMovimento : System.Windows.Controls.UserControl
{
    private const int Altura = 46;

    private readonly List<(Canvas Pista, List<FrameworkElement> Discos, int Pular, TextBlock Rotulo)> _faixas = [];
    private readonly StackPanel _pistas = new();
    private readonly TextBlock _medida = Pecas.Texto("");
    private readonly System.Windows.Controls.Button _botao;
    private readonly ComboBox _velocidade = Escolha(["240", "480", "960", "1440", "1920"], 2);
    private readonly ComboBox _quantas = Escolha(["2", "3", "4"], 1);
    private readonly ComboBox _naves = Escolha(["1", "2", "3", "4"], 0);
    private readonly ComboBox _fundo = Escolha(["Escuro", "Estrelas", "Cinza", "Grade"], 0);
    private readonly Stopwatch _relogio = new();
    private readonly int _hertz = Monitores.Principal().Atual;
    private TimeSpan _ultimoQuadro, _marca;
    private long _quadros;
    private int _naMarca;
    private bool _rodando;

    public TesteDeMovimento(bool telaCheia = false)
    {
        var tudo = new StackPanel();
        _botao = Pecas.Botao("Iniciar teste", () => { if (_rodando) Parar(); else Iniciar(); }, forte: true);
        var cabeca = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
        DockPanel.SetDock(_botao, Dock.Right);
        cabeca.Children.Add(_botao);
        if (!telaCheia)
        {
            var cheia = Pecas.Botao("Tela cheia", AbrirEmTelaCheia);
            cheia.Margin = new Thickness(0, 0, 8, 0);
            DockPanel.SetDock(cheia, Dock.Right);
            cabeca.Children.Add(cheia);
        }
        _medida.Text = $"Monitor em {_hertz} Hz. Quanto mais lisa e nítida a faixa de cima, mais ele está entregando.";
        _medida.VerticalAlignment = VerticalAlignment.Center;
        _medida.Margin = new Thickness(0, 0, 10, 0);
        cabeca.Children.Add(_medida);
        tudo.Children.Add(cabeca);

        var opcoes = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) };
        foreach (var (nome, caixa) in new[] { ("Velocidade", _velocidade), ("Faixas", _quantas), ("Naves", _naves), ("Fundo", _fundo) })
        {
            var campo = new StackPanel { Margin = new Thickness(0, 0, 10, 6) };
            campo.Children.Add(new TextBlock { Text = nome, Style = Pecas.Estilo("Label"), Margin = new Thickness(0, 0, 0, 4) });
            campo.Children.Add(caixa);
            opcoes.Children.Add(campo);
            if (caixa != _velocidade) caixa.SelectionChanged += (_, _) => Montar();
        }
        tudo.Children.Add(opcoes);
        tudo.Children.Add(_pistas);
        Montar();

        Content = tudo;
        Unloaded += (_, _) => Parar();
        IsVisibleChanged += (_, _) => { if (!IsVisible) Parar(); };
    }

    private static ComboBox Escolha(string[] itens, int inicial) => new() { ItemsSource = itens, SelectedIndex = inicial, Width = 110 };

    private void Montar()
    {
        _pistas.Children.Clear();
        _faixas.Clear();
        int faixas = int.Parse((string)_quantas.SelectedItem), naves = int.Parse((string)_naves.SelectedItem);
        var fundo = Fundo((string)_fundo.SelectedItem);
        for (int f = 0; f < faixas; f++)
        {
            int pular = 1 << f;
            var pista = new Canvas { Height = Altura, ClipToBounds = true, Background = fundo };
            var discos = Enumerable.Range(0, naves).Select(_ => (FrameworkElement)Disco()).ToList();
            foreach (var disco in discos)
            {
                Canvas.SetTop(disco, 8);
                pista.Children.Add(disco);
            }
            var rotulo = Pecas.Texto(pular == 1 ? "Todos os quadros" : $"1 em cada {pular}");
            rotulo.Foreground = Pecas.Cor((string)_fundo.SelectedItem == "Cinza" ? "Ink" : "Fg");
            Canvas.SetLeft(rotulo, 8);
            Canvas.SetTop(rotulo, Altura - 15);
            pista.Children.Add(rotulo);
            _faixas.Add((pista, discos, pular, rotulo));
            _pistas.Children.Add(new Border { Child = pista, BorderBrush = Pecas.Cor("Line"), BorderThickness = new Thickness(0, 0, 0, 1) });
        }
    }

    private static Brush Fundo(string nome)
    {
        if (nome == "Cinza") return new SolidColorBrush(Color.FromRgb(160, 160, 160));
        if (nome == "Escuro") return Pecas.Cor("Bg");

        var desenho = new DrawingGroup();
        void Por(Brush cor, Geometry forma) => desenho.Children.Add(new GeometryDrawing(cor, null, forma));
        Por(System.Windows.Media.Brushes.Black, new RectangleGeometry(new Rect(0, 0, 160, Altura)));
        if (nome == "Estrelas")
        {
            var sorteio = new Random(7);
            for (int i = 0; i < 60; i++)
            {
                double raio = sorteio.NextDouble() * 1.2 + 0.4;
                Por(System.Windows.Media.Brushes.White, new EllipseGeometry(new Point(sorteio.Next(160), sorteio.Next(Altura)), raio, raio));
            }
        }
        else
            for (int x = 0; x < 160; x += 20) Por(System.Windows.Media.Brushes.DimGray, new RectangleGeometry(new Rect(x, 0, 2, Altura)));

        return new DrawingBrush(desenho) { TileMode = TileMode.Tile, Viewport = new Rect(0, 0, 160, Altura), ViewportUnits = BrushMappingMode.Absolute };
    }

    private static Canvas Disco()
    {
        var disco = new Canvas { Width = 54, Height = 24 };
        void Por(Shape forma, double x, double y)
        {
            Canvas.SetLeft(forma, x);
            Canvas.SetTop(forma, y);
            disco.Children.Add(forma);
        }
        Por(new Ellipse { Width = 24, Height = 18, Fill = Pecas.Cor("Fg") }, 15, 0);
        Por(new Ellipse { Width = 54, Height = 14, Fill = Pecas.Cor("Destaque") }, 0, 8);
        for (int i = 0; i < 3; i++) Por(new Ellipse { Width = 4, Height = 4, Fill = Pecas.Cor("Ink") }, 12 + i * 13, 13);
        disco.RenderTransform = new TranslateTransform();
        return disco;
    }

    private void AbrirEmTelaCheia()
    {
        Parar();
        var teste = new TesteDeMovimento(telaCheia: true) { Margin = new Thickness(24), VerticalAlignment = VerticalAlignment.Center };
        var janela = new Window
        {
            Title = "Teste de movimento (Esc fecha)", Content = teste, WindowStyle = WindowStyle.None, WindowState = WindowState.Maximized,
            Background = Pecas.Cor("Bg"), Foreground = Pecas.Cor("Fg"), Owner = Window.GetWindow(this),
        };
        janela.KeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Escape) janela.Close(); };
        teste.Loaded += (_, _) => teste.Iniciar();
        janela.Show();
    }

    private void Iniciar()
    {
        if (_rodando) return;
        _rodando = true;
        _botao.Content = "Parar";
        (_quadros, _naMarca, _marca, _ultimoQuadro) = (0, 0, TimeSpan.Zero, TimeSpan.MinValue);
        _relogio.Restart();
        CompositionTarget.Rendering += Quadro;
    }

    private void Parar()
    {
        if (!_rodando) return;
        _rodando = false;
        CompositionTarget.Rendering -= Quadro;
        _botao.Content = "Iniciar teste";
    }

    private void Quadro(object? origem, EventArgs e)
    {
        if (e is RenderingEventArgs r)
        {
            if (r.RenderingTime == _ultimoQuadro) return;
            _ultimoQuadro = r.RenderingTime;
        }
        _quadros++;
        _naMarca++;
        var agora = _relogio.Elapsed;
        double velocidade = double.Parse((string)_velocidade.SelectedItem);
        foreach (var (pista, discos, pular, _) in _faixas)
        {
            if (_quadros % pular != 0) continue;
            double largura = Math.Max(1, pista.ActualWidth + 54);
            for (int i = 0; i < discos.Count; i++)
                ((TranslateTransform)discos[i].RenderTransform).X = (agora.TotalSeconds * velocidade + i * largura / discos.Count) % largura - 54;
        }
        double passado = (agora - _marca).TotalSeconds;
        if (passado < 0.5) return;
        double porSegundo = _naMarca / passado;
        (_naMarca, _marca) = (0, agora);
        _medida.Text = $"{porSegundo:0} quadros por segundo · monitor em {_hertz} Hz · {velocidade / Math.Max(1, porSegundo):0.0} pontos por quadro. Esperado: os dois primeiros números iguais.";
        foreach (var faixa in _faixas) faixa.Rotulo.Text = $"{porSegundo / faixa.Pular:0} por segundo";
    }
}

using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Folga;

/// <summary>
/// Teste de movimento com discos voadores: a mesma velocidade desenhada em todos os quadros, na metade e num
/// quarto deles. A diferença entre as faixas é o que os hertz do monitor entregam. A ideia é a do testufo.com,
/// com desenho próprio.
/// </summary>
public sealed class TesteDeMovimento : System.Windows.Controls.UserControl
{
    private const double Velocidade = 960; // pontos por segundo
    private const int Altura = 46;

    private readonly List<(Canvas Pista, FrameworkElement Disco, int Pular, TextBlock Rotulo)> _faixas = [];
    private readonly TextBlock _medida = Pecas.Texto("");
    private readonly System.Windows.Controls.Button _botao;
    private readonly Stopwatch _relogio = new();
    private TimeSpan _ultimoQuadro, _marca;
    private long _quadros;
    private int _naMarca;
    private bool _rodando;

    public TesteDeMovimento()
    {
        var tudo = new StackPanel();
        _botao = Pecas.Botao("Iniciar teste", () => { if (_rodando) Parar(); else Iniciar(); }, forte: true);
        var cabeca = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
        DockPanel.SetDock(_botao, Dock.Right);
        cabeca.Children.Add(_botao);
        _medida.Text = "Compare as faixas: quanto mais lisa e nítida a de cima, mais o monitor está entregando.";
        _medida.VerticalAlignment = VerticalAlignment.Center;
        cabeca.Children.Add(_medida);
        tudo.Children.Add(cabeca);

        foreach (var (nome, pular) in new[] { ("Todos os quadros", 1), ("Metade", 2), ("Um quarto", 4) })
        {
            var pista = new Canvas { Height = Altura, ClipToBounds = true, Background = Pecas.Cor("Bg") };
            var disco = Disco();
            Canvas.SetTop(disco, 8);
            Canvas.SetLeft(disco, 8);
            var rotulo = Pecas.Texto(nome);
            Canvas.SetLeft(rotulo, 8);
            Canvas.SetTop(rotulo, Altura - 15);
            pista.Children.Add(disco);
            pista.Children.Add(rotulo);
            _faixas.Add((pista, disco, pular, rotulo));
            tudo.Children.Add(new Border { Child = pista, BorderBrush = Pecas.Cor("Line"), BorderThickness = new Thickness(0, 0, 0, 1) });
        }
        Content = tudo;
        Unloaded += (_, _) => Parar();
        IsVisibleChanged += (_, _) => { if (!IsVisible) Parar(); };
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
        Por(new Ellipse { Width = 24, Height = 18, Fill = Pecas.Cor("Fg") }, 15, 0);          // cúpula
        Por(new Ellipse { Width = 54, Height = 14, Fill = Pecas.Cor("Destaque") }, 0, 8);     // corpo
        for (int i = 0; i < 3; i++) Por(new Ellipse { Width = 4, Height = 4, Fill = Pecas.Cor("Ink") }, 12 + i * 13, 13);
        disco.RenderTransform = new TranslateTransform();
        return disco;
    }

    private void Iniciar()
    {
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
        // O evento pode repetir para o mesmo quadro: só conta quando o tempo de desenho muda.
        if (e is RenderingEventArgs r)
        {
            if (r.RenderingTime == _ultimoQuadro) return;
            _ultimoQuadro = r.RenderingTime;
        }
        _quadros++;
        _naMarca++;
        var agora = _relogio.Elapsed;
        foreach (var (pista, disco, pular, _) in _faixas)
        {
            if (_quadros % pular != 0) continue;
            double largura = Math.Max(1, pista.ActualWidth + disco.Width);
            ((TranslateTransform)disco.RenderTransform).X = agora.TotalSeconds * Velocidade % largura - disco.Width - 8;
        }
        double passado = (agora - _marca).TotalSeconds;
        if (passado < 0.5) return;
        double porSegundo = _naMarca / passado;
        (_naMarca, _marca) = (0, agora);
        _medida.Text = $"Desenhando {porSegundo:0} quadros por segundo.";
        for (int i = 0; i < _faixas.Count; i++)
            _faixas[i].Rotulo.Text = $"{porSegundo / _faixas[i].Pular:0} por segundo";
    }
}

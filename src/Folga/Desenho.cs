using System.Globalization;
using System.Windows;
using System.Windows.Media;
using Brush = System.Windows.Media.Brush;
using FlowDirection = System.Windows.FlowDirection;
using FontFamily = System.Windows.Media.FontFamily;
using Pen = System.Windows.Media.Pen;
using Point = System.Windows.Point;
using Size = System.Windows.Size;

namespace Folga;

public sealed class Desenho : FrameworkElement
{
    private const int Pontos = 60;
    private readonly Queue<double> _historico = new();
    private string _texto = "--", _unidade = "";
    private double _fracao;

    public string Estilo { get; set; } = "Anel";
    public Brush Cor { get; set; } = Pecas.Cor("Destaque");

    public Desenho() => Height = 130;

    public void Mostrar(double? valor, double teto, string texto, string unidade)
    {
        _texto = valor == null ? "--" : texto;
        _unidade = valor == null ? "" : unidade;
        _fracao = valor is { } v && teto > 0 ? Math.Clamp(v / teto, 0, 1) : 0;
        _historico.Enqueue(_fracao);
        while (_historico.Count > Pontos) _historico.Dequeue();
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        if (ActualWidth < 20 || ActualHeight < 20) return;
        if (Estilo == "Anel") Anel(dc);
        else if (Estilo == "Gráfico") Grafico(dc);
        else
        {
            var numero = Escrever(_texto, 44, Cor, true);
            var unidade = Escrever(_unidade, 13, Pecas.Cor("Muted"), false);
            double x = (ActualWidth - numero.Width - unidade.Width - 4) / 2, y = (ActualHeight - numero.Height) / 2;
            dc.DrawText(numero, new Point(x, y));
            dc.DrawText(unidade, new Point(x + numero.Width + 4, y + numero.Height - unidade.Height - 6));
        }
    }

    private void Anel(DrawingContext dc)
    {
        const double grossura = 9;
        double raio = Math.Min(ActualWidth, ActualHeight) / 2 - grossura;
        var centro = new Point(ActualWidth / 2, ActualHeight / 2);
        dc.DrawEllipse(null, new Pen(Pecas.Cor("Line"), grossura), centro, raio, raio);

        if (_fracao > 0.001)
        {
            Point Em(double fracao)
            {
                double angulo = (fracao * 360 - 90) * Math.PI / 180;
                return new Point(centro.X + raio * Math.Cos(angulo), centro.Y + raio * Math.Sin(angulo));
            }
            double ate = Math.Min(_fracao, 0.9999);
            var arco = new StreamGeometry();
            using (var g = arco.Open())
            {
                g.BeginFigure(Em(0), false, false);
                g.ArcTo(Em(ate), new Size(raio, raio), 0, ate > 0.5, SweepDirection.Clockwise, true, false);
            }
            dc.DrawGeometry(null, new Pen(Cor, grossura) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, arco);
        }

        var numero = Escrever(_texto, 26, Pecas.Cor("Fg"), true);
        var unidade = Escrever(_unidade, 11, Pecas.Cor("Muted"), false);
        dc.DrawText(numero, new Point(centro.X - numero.Width / 2, centro.Y - numero.Height / 2 - 5));
        dc.DrawText(unidade, new Point(centro.X - unidade.Width / 2, centro.Y + numero.Height / 2 - 8));
    }

    private void Grafico(DrawingContext dc)
    {
        var numero = Escrever(_texto + (_unidade.Length > 0 ? " " + _unidade : ""), 20, Pecas.Cor("Fg"), true);
        dc.DrawText(numero, new Point(0, 0));
        double topo = numero.Height + 6, altura = ActualHeight - topo - 2;
        dc.DrawLine(new Pen(Pecas.Cor("Line"), 1), new Point(0, topo + altura), new Point(ActualWidth, topo + altura));
        if (_historico.Count < 2) return;

        var valores = _historico.ToArray();
        double passo = ActualWidth / (Pontos - 1), inicio = ActualWidth - passo * (valores.Length - 1);
        var linha = new StreamGeometry();
        using (var g = linha.Open())
        {
            g.BeginFigure(new Point(inicio, topo + altura * (1 - valores[0])), false, false);
            for (int i = 1; i < valores.Length; i++) g.LineTo(new Point(inicio + i * passo, topo + altura * (1 - valores[i])), true, true);
        }
        dc.DrawGeometry(null, new Pen(Cor, 2), linha);
    }

    private FormattedText Escrever(string texto, double tamanho, Brush cor, bool forte) => new(
        texto, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
        new Typeface((FontFamily)System.Windows.Application.Current.FindResource("Titulos"), FontStyles.Normal,
                     forte ? FontWeights.SemiBold : FontWeights.Normal, FontStretches.Normal),
        tamanho, cor, VisualTreeHelper.GetDpi(this).PixelsPerDip);
}

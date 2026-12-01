using System.Windows;
using System.Windows.Controls;
using Folga.Core;
using Button = System.Windows.Controls.Button;
using Orientation = System.Windows.Controls.Orientation;

namespace Folga;

public sealed class BotaoIa : System.Windows.Controls.UserControl
{
    private readonly TextBlock _texto = new() { Text = "Analisar com IA", VerticalAlignment = VerticalAlignment.Center };

    public BotaoIa()
    {
        var conteudo = new StackPanel { Orientation = Orientation.Horizontal };
        conteudo.Children.Add(new TextBlock
        {
            Text = "", FontFamily = (System.Windows.Media.FontFamily)System.Windows.Application.Current.FindResource("Icons"),
            Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center,
        });
        conteudo.Children.Add(_texto);
        var botao = new Button { Content = conteudo, Style = Pecas.Estilo("Botao") };
        botao.Click += (_, _) => (Window.GetWindow(this) as MainWindow)?.PerguntarIa(Foco, Extra?.Invoke() ?? "", Titulo);
        Content = botao;
        HorizontalAlignment = System.Windows.HorizontalAlignment.Left;
        VerticalAlignment = VerticalAlignment.Center;
    }

    public string Foco { get; set; } = "geral";
    public string? Titulo { get; set; }
    public Func<string>? Extra { get; set; }
    public string Texto { get => _texto.Text; set => _texto.Text = value; }
}

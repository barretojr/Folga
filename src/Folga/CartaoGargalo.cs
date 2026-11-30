using System.Windows;
using System.Windows.Controls;
using Folga.Core;
using Button = System.Windows.Controls.Button;

namespace Folga;

public sealed class CartaoGargalo : System.Windows.Controls.UserControl
{
    private readonly TextBlock _situacao = Pecas.Texto("");
    private readonly StackPanel _conclusoes = new();
    private readonly Button _botao = new() { Style = Pecas.Estilo("BotaoForte"), VerticalAlignment = VerticalAlignment.Top };
    private Diagnostico? _mostrado;
    private App? _app;

    public CartaoGargalo()
    {
        var textos = new StackPanel { Margin = new Thickness(0, 0, 14, 0) };
        textos.Children.Add(new TextBlock { Text = "O que limita o seu jogo?", FontSize = 13.5, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
        textos.Children.Add(_situacao);
        var cabeca = new DockPanel();
        DockPanel.SetDock(_botao, Dock.Right);
        cabeca.Children.Add(_botao);
        cabeca.Children.Add(textos);

        var tudo = new StackPanel();
        tudo.Children.Add(cabeca);
        tudo.Children.Add(_conclusoes);
        Content = new Border { Style = Pecas.Estilo("CardBorder"), Margin = new Thickness(0, 12, 12, 0), Child = tudo };

        _botao.Click += (_, _) =>
        {
            if (_app == null) return;
            if (_app.MedindoGargalo) _app.TerminarGargalo(); else _app.MedirGargalo();
            Mostrar(_app);
        };
    }

    public void Mostrar(App app)
    {
        _app = app;
        var amostras = app.AmostrasDoGargalo;
        _botao.Visibility = Environment.IsPrivilegedProcess ? Visibility.Visible : Visibility.Collapsed;
        _botao.Content = app.MedindoGargalo ? "Parar e ver o resultado" : "Medir";
        _situacao.Text = app.MedindoGargalo
                ? amostras.Count == 0
                    ? "Esperando o jogo. Entre nele e jogue normalmente; pode fechar o Folga na bandeja."
                    : app.Gravando ? $"Gravando {amostras[0].Jogo}. O resultado sai quando você encerrar."
                    : $"Medindo {amostras[0].Jogo}: {amostras.Count} de {Gargalo.SegundosIdeais} s de jogo."
            : app.AvisoDoGargalo.Length > 0 ? app.AvisoDoGargalo
            : app.UltimoGargalo is { } d ? $"{d.Jogo}: {d.Segundos} s medidos, perto de {d.FpsTipico:0} FPS."
            : !Environment.IsPrivilegedProcess ? "A medição lê o FPS e os sensores, e o Windows só deixa como administrador."
            : "Aperte Medir, entre no jogo e jogue 3 minutos. O Folga diz se quem segura é a placa de vídeo, o processador, a memória ou o calor.";

        if (_mostrado == app.UltimoGargalo) return;
        _mostrado = app.UltimoGargalo;
        _conclusoes.Children.Clear();
        foreach (var c in _mostrado?.Conclusoes ?? [])
        {
            var item = new StackPanel { Margin = new Thickness(0, 14, 0, 0) };
            item.Children.Add(new TextBlock { Text = c.Titulo, FontSize = 15, FontWeight = FontWeights.SemiBold, Foreground = Pecas.Cor("Destaque"), TextWrapping = TextWrapping.Wrap });
            item.Children.Add(Pecas.Texto(c.Detalhe));
            _conclusoes.Children.Add(item);
        }
    }
}

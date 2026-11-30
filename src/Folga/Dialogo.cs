using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Folga;

/// <summary>Pergunta de confirmação com o visual do Folga. Enter e Esc cancelam: apagar exige clicar.</summary>
public static class Dialogo
{
    public static bool Perguntar(Window dono, string titulo, string texto, string sim) =>
        Criar(dono, titulo, texto, sim).ShowDialog() == true;

    /// <summary>Responde "não" sozinho se ninguém clicar: serve para quando a tela pode ter apagado.</summary>
    public static bool PerguntarComPrazo(Window dono, string titulo, string texto, string sim, TimeSpan prazo)
    {
        var janela = Criar(dono, titulo, texto, sim);
        var relogio = new System.Windows.Threading.DispatcherTimer { Interval = prazo };
        relogio.Tick += (_, _) => { relogio.Stop(); janela.Close(); };
        relogio.Start();
        bool resposta = janela.ShowDialog() == true;
        relogio.Stop();
        return resposta;
    }

    internal static Window Criar(Window? dono, string titulo, string texto, string sim)
    {
        Style E(string chave) => (Style)System.Windows.Application.Current.FindResource(chave);
        Brush C(string chave) => (Brush)System.Windows.Application.Current.FindResource(chave);

        var janela = new Window
        {
            Owner = dono, Title = "Folga", Width = 460, SizeToContent = SizeToContent.Height,
            WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent,
            ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, FontFamily = new FontFamily("Segoe UI"),
            Foreground = C("Fg"),
            WindowStartupLocation = dono == null ? WindowStartupLocation.CenterScreen : WindowStartupLocation.CenterOwner,
        };

        var cancelar = new System.Windows.Controls.Button
        {
            Content = "Cancelar", Style = E("Botao"), IsCancel = true, IsDefault = true, Margin = new Thickness(0, 0, 10, 0),
        };
        var confirmar = new System.Windows.Controls.Button { Content = sim, Style = E("BotaoForte") };
        confirmar.Click += (_, _) => janela.DialogResult = true;

        var botoes = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, HorizontalAlignment = System.Windows.HorizontalAlignment.Right };
        botoes.Children.Add(cancelar);
        botoes.Children.Add(confirmar);

        var corpo = new StackPanel();
        corpo.Children.Add(new Border
        {
            Width = 44, Height = 4, CornerRadius = new CornerRadius(2), Background = C("DestaqueForte"),
            HorizontalAlignment = System.Windows.HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 14),
        });
        corpo.Children.Add(new TextBlock { Text = titulo, FontSize = 20, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
        corpo.Children.Add(new ScrollViewer
        {
            MaxHeight = 320, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Margin = new Thickness(0, 12, 0, 20),
            Content = new TextBlock { Text = texto, TextWrapping = TextWrapping.Wrap, Foreground = C("Muted"), FontSize = 13, LineHeight = 20 },
        });
        corpo.Children.Add(botoes);

        var moldura = new Border
        {
            Background = C("Card"), BorderBrush = C("LineStrong"), BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(18), Padding = new Thickness(26), Child = corpo,
        };
        moldura.MouseLeftButtonDown += (_, e) => { if (e.ButtonState == MouseButtonState.Pressed) janela.DragMove(); };
        janela.Content = moldura;
        return janela;
    }
}

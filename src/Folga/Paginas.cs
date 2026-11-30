// Peças comuns das páginas montadas em código e a página Otimizar.
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Folga.Core;
using Button = System.Windows.Controls.Button;
using CheckBox = System.Windows.Controls.CheckBox;
using Orientation = System.Windows.Controls.Orientation;

namespace Folga;

internal static class Pecas
{
    public static Style Estilo(string chave) => (Style)System.Windows.Application.Current.FindResource(chave);
    public static Brush Cor(string chave) => (Brush)System.Windows.Application.Current.FindResource(chave);

    public static TextBlock Titulo(string t) => new() { Text = t, Style = Estilo("Titulo") };
    public static TextBlock Texto(string t) => new() { Text = t, Style = Estilo("Apagado") };
    public static TextBlock Secao(string t) => new() { Text = t, Style = Estilo("Label"), Margin = new Thickness(0, 20, 0, 4) };

    public static Button Botao(string t, Action acao, bool forte = false)
    {
        var b = new Button { Content = t, Style = Estilo(forte ? "BotaoForte" : "Botao"), VerticalAlignment = VerticalAlignment.Center };
        b.Click += (_, _) => acao();
        return b;
    }

    /// <summary>Linha com título, explicação e um controle à direita, separada da próxima por um fio.</summary>
    public static Border Linha(string titulo, string detalhe, UIElement direita, UIElement? esquerda = null)
    {
        var painel = new DockPanel();
        DockPanel.SetDock(direita, Dock.Right);
        painel.Children.Add(direita);
        if (esquerda != null) { DockPanel.SetDock(esquerda, Dock.Left); painel.Children.Add(esquerda); }
        var textos = new StackPanel { Margin = new Thickness(0, 0, 14, 0) };
        textos.Children.Add(new TextBlock { Text = titulo, FontSize = 13.5, TextWrapping = TextWrapping.Wrap });
        if (detalhe.Length > 0) textos.Children.Add(Texto(detalhe));
        painel.Children.Add(textos);
        return new Border
        {
            Child = painel, BorderBrush = Cor("Line"), BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(0, 10, 0, 10), Margin = new Thickness(0, 0, 12, 0),
        };
    }

    public static ScrollViewer Rolagem(UIElement conteudo) => new() { Content = conteudo, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
}

public sealed class PaginaOtimizar : System.Windows.Controls.UserControl
{
    private readonly Otimizador _otimizador = new();
    private readonly StackPanel _ajustes = new();
    private readonly StackPanel _apps = new();
    private readonly TextBlock _status = Pecas.Texto("Cada ajuste guarda o valor que existia: desligar volta como era.");

    public PaginaOtimizar()
    {
        var tudo = new StackPanel();
        tudo.Children.Add(Pecas.Titulo("Otimizar o Windows"));
        tudo.Children.Add(_status);
        tudo.Children.Add(_ajustes);
        tudo.Children.Add(Pecas.Secao("Debloat: apps que vêm com o Windows"));
        tudo.Children.Add(Pecas.Texto("Remove só para o seu usuário. Para ter de volta, instale pela Microsoft Store."));
        tudo.Children.Add(_apps);
        Content = Pecas.Rolagem(tudo);
    }

    public async void Mostrar(App app)
    {
        MontarAjustes();
        await MontarApps();
    }

    internal void MontarAjustes()
    {
        _ajustes.Children.Clear();
        _ajustes.Children.Add(CartaoBoost.Criar(_otimizador, t => _status.Text = t, MontarAjustes));
        foreach (var grupo in Otimizador.Todas.GroupBy(o => o.Grupo))
        {
            _ajustes.Children.Add(Pecas.Secao(grupo.Key));
            foreach (var o in grupo)
            {
                bool pode = !o.PrecisaAdmin || Environment.IsPrivilegedProcess;
                var chave = new CheckBox { VerticalAlignment = VerticalAlignment.Center, IsEnabled = pode, Margin = new Thickness(0, 0, 8, 0) };
                try { chave.IsChecked = _otimizador.Ligada(o); }
                catch (Exception e) when (e is System.Security.SecurityException or UnauthorizedAccessException) { chave.IsEnabled = false; }
                chave.Click += (_, _) => Alternar(o, chave);
                _ajustes.Children.Add(Pecas.Linha(o.Titulo, o.Descricao + (pode ? "" : " Precisa de administrador."), new Border(), chave));
            }
        }
    }

    private void Alternar(Otimizacao o, CheckBox chave)
    {
        bool ligar = chave.IsChecked == true;
        try
        {
            if (ligar) { _otimizador.Aplicar(o); _status.Text = $"{o.Titulo}: ligado."; }
            else _status.Text = _otimizador.Desfazer(o)
                    ? $"{o.Titulo}: voltou como era."
                    : $"{o.Titulo}: já estava assim antes do Folga, então não mexi.";
        }
        catch (Exception e) { _status.Text = $"{o.Titulo}: o Windows não deixou ({e.Message})"; }
        chave.IsChecked = _otimizador.Ligada(o);
    }

    private async Task MontarApps()
    {
        _apps.Children.Clear();
        _apps.Children.Add(Pecas.Texto("Procurando…"));
        var instalados = await Task.Run(Debloat.Instalados);
        _apps.Children.Clear();
        if (instalados.Count == 0) { _apps.Children.Add(Pecas.Texto("Nenhum app da lista está instalado.")); return; }

        var marcas = new List<(AppDeFabrica App, CheckBox Caixa)>();
        foreach (var a in instalados)
        {
            var caixa = new CheckBox { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
            marcas.Add((a, caixa));
            _apps.Children.Add(Pecas.Linha(a.Nome, a.Pacote, new Border(), caixa));
        }
        var remover = Pecas.Botao("Remover marcados", () => { }, forte: true);
        remover.HorizontalAlignment = System.Windows.HorizontalAlignment.Left;
        remover.Click += async (_, _) =>
        {
            var escolhidos = marcas.Where(m => m.Caixa.IsChecked == true).Select(m => m.App).ToList();
            if (escolhidos.Count == 0) { _status.Text = "Marque o que quer remover."; return; }
            if (!Dialogo.Perguntar(Window.GetWindow(this)!, $"Remover {escolhidos.Count} app(s)?",
                    string.Join("\n", escolhidos.Select(a => "• " + a.Nome)) + "\n\nDados salvos dentro deles se perdem.", "Remover")) return;
            remover.IsEnabled = false;
            _status.Text = "Removendo…";
            int ok = await Task.Run(() => escolhidos.Count(Debloat.Remover));
            _status.Text = $"{ok} de {escolhidos.Count} removidos.";
            await MontarApps();
        };
        _apps.Children.Add(remover);
    }
}

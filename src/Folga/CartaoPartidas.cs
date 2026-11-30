using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using Folga.Core;
using Button = System.Windows.Controls.Button;
using CheckBox = System.Windows.Controls.CheckBox;
using ComboBox = System.Windows.Controls.ComboBox;

namespace Folga;

public sealed class CartaoPartidas : System.Windows.Controls.UserControl
{
    private static readonly string[] Cantos = ["Em cima à esquerda", "Em cima à direita", "Embaixo à esquerda", "Embaixo à direita"];

    private readonly StackPanel _lista = new();
    private readonly StackPanel _opcoes = new();
    private readonly TextBlock _situacao = Pecas.Texto("");
    private readonly Button _gravar = new() { Style = Pecas.Estilo("BotaoForte"), VerticalAlignment = VerticalAlignment.Top };
    private App? _app;
    private bool _gravavaAntes, _montado;

    public CartaoPartidas()
    {
        var textos = new StackPanel { Margin = new Thickness(0, 0, 14, 0) };
        textos.Children.Add(new TextBlock { Text = "Overlay e partidas gravadas", FontSize = 13.5, FontWeight = FontWeights.SemiBold });
        textos.Children.Add(_situacao);
        var cabeca = new DockPanel();
        DockPanel.SetDock(_gravar, Dock.Right);
        cabeca.Children.Add(_gravar);
        cabeca.Children.Add(textos);

        var tudo = new StackPanel();
        tudo.Children.Add(cabeca);
        tudo.Children.Add(new Expander { Header = "O que o overlay mostra", Content = _opcoes, Margin = new Thickness(0, 10, 0, 0) });
        tudo.Children.Add(_lista);
        Content = new Border { Style = Pecas.Estilo("CardBorder"), Margin = new Thickness(0, 12, 12, 0), Child = tudo };

        _gravar.Click += (_, _) =>
        {
            if (_app == null) return;
            _app.AlternarGravacao();
            Mostrar(_app);
        };
    }

    public void Mostrar(App app)
    {
        _app = app;
        _gravar.Visibility = Environment.IsPrivilegedProcess ? Visibility.Visible : Visibility.Collapsed;
        _gravar.IsEnabled = !app.MedindoGargalo || app.Gravando;
        _gravar.Content = app.Gravando ? "Encerrar gravação" : "Gravar partida";
        int segundos = app.AmostrasDoGargalo.Count;
        _situacao.Text = app.Gravando
            ? $"Gravando: {segundos / 60:00}:{segundos % 60:00} de jogo."
            : $"Grava FPS, processador, placa e memória segundo a segundo e sugere o que mudar. Atalhos: overlay {Ou(app.Config.AtalhoMonitor)}, gravar {Ou(app.Config.AtalhoGravar)}.";

        if (!_montado) MontarOpcoes(app);
        if (!_montado || _gravavaAntes != app.MedindoGargalo) Listar(app);
        (_montado, _gravavaAntes) = (true, app.MedindoGargalo);

        static string Ou(string atalho) => atalho.Length > 0 ? atalho : "sem atalho";
    }

    private void MontarOpcoes(App app)
    {
        var itens = new WrapPanel { Margin = new Thickness(0, 8, 0, 8) };
        foreach (var (id, nome) in new[] { ("detalhe", "1% low e tempo"), ("grafico", "Gráfico"), ("uso", "Uso do PC"), ("temperatura", "Temperaturas") })
        {
            var caixa = new CheckBox { Content = nome, IsChecked = app.Config.ItensDoOverlay.Contains(id), Margin = new Thickness(0, 0, 16, 6) };
            caixa.Click += (_, _) =>
            {
                app.Config.ItensDoOverlay.Remove(id);
                if (caixa.IsChecked == true) app.Config.ItensDoOverlay.Add(id);
                app.Config.Salvar();
            };
            itens.Children.Add(caixa);
        }
        var canto = new ComboBox { ItemsSource = Cantos, SelectedIndex = Math.Clamp(app.Config.CantoDoOverlay, 0, 3), Width = 220, HorizontalAlignment = System.Windows.HorizontalAlignment.Left };
        canto.SelectionChanged += (_, _) => { app.Config.CantoDoOverlay = canto.SelectedIndex; app.Config.Salvar(); };
        _opcoes.Children.Add(itens);
        _opcoes.Children.Add(canto);
    }

    private void Listar(App app)
    {
        _lista.Children.Clear();
        foreach (var p in app.Partidas.Ler().Take(8))
        {
            var botoes = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var abrir = new Button { Content = "Ver os dados", Style = Pecas.Estilo("Link") };
            abrir.Click += (_, _) =>
            {
                string explorer = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
                Process.Start(new ProcessStartInfo(explorer, $"/select,\"{app.Partidas.CaminhoDe(p)}\"") { UseShellExecute = false })?.Dispose();
            };
            var apagar = new Button { Content = "Apagar", Style = Pecas.Estilo("Link"), Margin = new Thickness(12, 0, 0, 0) };
            apagar.Click += (_, _) =>
            {
                if (!Dialogo.Perguntar(Window.GetWindow(this)!, "Apagar esta gravação?", $"{p.Jogo}, {p.Inicio:dd/MM HH:mm}.", "Apagar")) return;
                app.Partidas.Apagar(p);
                Listar(app);
            };
            botoes.Children.Add(abrir);
            botoes.Children.Add(apagar);

            string uso = (p.Cpu is { } c ? $" · CPU {c:0}%" : "") + (p.Gpu is { } g ? $" · GPU {g:0}%" : "") + $" · RAM {p.Ram:0}%";
            string detalhe = $"{p.FpsMedio:0} FPS (pior 1%: {p.FpsPior1:0}) · {p.Segundos / 60} min {p.Segundos % 60} s{uso}\n" +
                             string.Join(" ", p.Conclusoes.Select(t => t + ".")) + "\n" + string.Join(" ", p.Sugestoes);
            _lista.Children.Add(Pecas.Linha($"{p.Jogo} · {p.Inicio:dd/MM HH:mm}", detalhe, botoes));
        }
    }
}

using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Folga.Core;
using Button = System.Windows.Controls.Button;
using CheckBox = System.Windows.Controls.CheckBox;
using ComboBox = System.Windows.Controls.ComboBox;

namespace Folga;

public sealed class CartaoPartidas : System.Windows.Controls.UserControl
{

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
        tudo.Children.Add(new BotaoIa { Foco = "jogos", Titulo = "Partidas gravadas", Margin = new Thickness(0, 10, 0, 0) });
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
        var colunas = new UniformGrid { Columns = 4, Margin = new Thickness(0, 10, 0, 4) };
        foreach (var grupo in Overlay.Itens.GroupBy(i => i.Grupo))
        {
            var coluna = new StackPanel { Margin = new Thickness(0, 0, 12, 0) };
            coluna.Children.Add(new TextBlock { Text = grupo.Key, Style = Pecas.Estilo("Label") });
            foreach (var item in grupo)
            {
                var chave = new CheckBox
                {
                    Content = new TextBlock { Text = item.Nome, TextWrapping = TextWrapping.Wrap },
                    IsChecked = app.Config.ItensDoOverlay.Contains(item.Id), Style = Pecas.Estilo("Interruptor"),
                    Margin = new Thickness(0, 0, 0, 8),
                };
                chave.Click += (_, _) =>
                {
                    app.Config.ItensDoOverlay.Remove(item.Id);
                    if (chave.IsChecked == true) app.Config.ItensDoOverlay.Add(item.Id);
                    app.Config.Salvar();
                };
                coluna.Children.Add(chave);
            }
            colunas.Children.Add(coluna);
        }
        _opcoes.Children.Add(colunas);

        var linha = new WrapPanel { Margin = new Thickness(0, 4, 0, 4) };
        void Lista(string rotulo, string[] nomes, int escolhido, Action<int> mudar, double largura)
        {
            var texto = Pecas.Texto(rotulo);
            texto.VerticalAlignment = VerticalAlignment.Center;
            texto.Margin = new Thickness(0, 0, 8, 0);
            var caixa = new ComboBox { ItemsSource = nomes, SelectedIndex = escolhido, Width = largura, Margin = new Thickness(0, 0, 16, 6) };
            caixa.SelectionChanged += (_, _) => { mudar(Math.Max(0, caixa.SelectedIndex)); app.Config.Salvar(); };
            linha.Children.Add(texto);
            linha.Children.Add(caixa);
        }
        Lista("Formato", Overlay.Formatos, Math.Clamp(app.Config.FormatoDoOverlay, 0, Overlay.Formatos.Length - 1), v => app.Config.FormatoDoOverlay = v, 180);
        Lista("Onde", Overlay.Cantos, Math.Clamp(app.Config.CantoDoOverlay, 0, Overlay.Cantos.Length - 1), v => app.Config.CantoDoOverlay = v, 190);
        Lista("Tamanho", Overlay.Tamanhos.Select(t => t.Nome).ToArray(), Math.Max(0, Array.FindIndex(Overlay.Tamanhos, t => t.Id == app.Config.TamanhoDoOverlay)),
              v => app.Config.TamanhoDoOverlay = Overlay.Tamanhos[v].Id, 110);
        Lista("Fundo", Overlay.Fundos.Select(o => o == 0 ? "Sem fundo" : $"{o}%").ToArray(), Math.Max(0, Array.IndexOf(Overlay.Fundos, app.Config.OpacidadeDoOverlay)),
              v => app.Config.OpacidadeDoOverlay = Overlay.Fundos[v], 120);
        _opcoes.Children.Add(linha);
        var ver = Pecas.Botao("Mostrar ou esconder o overlay", app.AlternarMonitor);
        ver.HorizontalAlignment = System.Windows.HorizontalAlignment.Left;
        _opcoes.Children.Add(ver);
    }

    private void Listar(App app)
    {
        _lista.Children.Clear();
        var todas = app.Partidas.Ler();
        foreach (var p in todas.Take(8))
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
                             (p.PiorQuadroMs > 0 ? $"Engasgos: {p.Engasgos} · pior quadro {p.PiorQuadroMs:0} ms\n" : "") +
                             (Partidas.Comparar(p, todas) is { Length: > 0 } mudou ? mudou + "\n" : "") +
                             string.Join(" ", p.Conclusoes.Select(t => t + ".")) + "\n" + string.Join(" ", p.Sugestoes);
            _lista.Children.Add(Pecas.Linha($"{p.Jogo} · {p.Inicio:dd/MM HH:mm}", detalhe, botoes));
        }
    }
}

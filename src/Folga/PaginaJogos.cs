// Jogos: lista à esquerda; à direita, o nível entre desempenho e qualidade e o que vai mudar.
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Folga.Core;
using CheckBox = System.Windows.Controls.CheckBox;
using Orientation = System.Windows.Controls.Orientation;
using RadioButton = System.Windows.Controls.RadioButton;

namespace Folga;

public sealed class PaginaJogos : System.Windows.Controls.UserControl
{
    private readonly StackPanel _lista = new();
    private readonly StackPanel _detalhe = new() { Margin = new Thickness(0, 0, 12, 0) };
    private readonly TextBlock _rede = Pecas.Texto("");
    private readonly CheckBox _modo = new() { Content = "Modo jogo: fechar o grupo antes de abrir" };
    private readonly CheckBox _monitor = new();
    private App? _app;
    private Jogo? _escolhido;
    private int? _nivel; // null = o recomendado para este PC
    private Maquina? _maquina;
    private string _recado = "";

    public PaginaJogos()
    {
        var topo = new StackPanel { Margin = new Thickness(0, 0, 0, 14) };
        topo.Children.Add(Pecas.Titulo("Jogos"));
        _modo.Margin = new Thickness(0, 6, 0, 8);
        _modo.Click += (_, _) => { if (_app != null) { _app.Config.ModoJogoAoJogar = _modo.IsChecked == true; _app.Config.Salvar(); } };
        topo.Children.Add(_modo);
        _monitor.Margin = new Thickness(0, 0, 0, 8);
        _monitor.Click += (_, _) => _app?.AlternarMonitor();
        topo.Children.Add(_monitor);

        var testar = Pecas.Botao("Testar ping", () => { });
        testar.Click += async (_, _) =>
        {
            testar.IsEnabled = false;
            _rede.Text = "Testando…";
            var r = await Jogos.TestarRede();
            _rede.Text = r.PerdaPorcento == 100 ? "Sem resposta."
                : $"Ping {r.MediaMs:0} ms · variação {r.VariacaoMs:0.#} ms · perda {r.PerdaPorcento}%";
            testar.IsEnabled = true;
        };
        var rede = new StackPanel { Orientation = Orientation.Horizontal };
        _rede.Margin = new Thickness(10, 0, 0, 0);
        _rede.VerticalAlignment = VerticalAlignment.Center;
        rede.Children.Add(testar);
        rede.Children.Add(_rede);
        topo.Children.Add(rede);

        var colunas = new Grid();
        colunas.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(230) });
        colunas.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
        colunas.ColumnDefinitions.Add(new ColumnDefinition());
        var esquerda = new Border
        {
            Child = Pecas.Rolagem(_lista), BorderBrush = Pecas.Cor("Line"), BorderThickness = new Thickness(0, 0, 1, 0),
        };
        var direita = Pecas.Rolagem(_detalhe);
        Grid.SetColumn(direita, 2);
        colunas.Children.Add(esquerda);
        colunas.Children.Add(direita);

        var tudo = new DockPanel();
        DockPanel.SetDock(topo, Dock.Top);
        tudo.Children.Add(topo);
        tudo.Children.Add(colunas);
        Content = tudo;
        Unloaded += (_, _) => { if (_app != null) _app.MonitorMudou -= MarcarMonitor; };
    }

    public async void Mostrar(App app)
    {
        _app = app;
        _modo.IsChecked = app.Config.ModoJogoAoJogar;
        _monitor.Content = $"Monitor de quadros na tela ({app.Config.AtalhoMonitor})" +
                           (Environment.IsPrivilegedProcess ? "" : " · o FPS precisa de administrador");
        app.MonitorMudou -= MarcarMonitor;
        app.MonitorMudou += MarcarMonitor;
        MarcarMonitor();
        await Carregar();
    }

    private void MarcarMonitor() => _monitor.IsChecked = _app?.MonitorLigado == true;

    internal async Task Carregar()
    {
        _maquina ??= await Task.Run(Maquina.Ler);
        var jogos = await Task.Run(() => Jogos.Listar()
            .Select(j => (Jogo: j, Ajusta: AjusteDeJogo.Localizar(j) != null))
            // Os que dá para ajustar aparecem primeiro.
            .OrderByDescending(j => j.Ajusta).ToList());
        _lista.Children.Clear();
        if (jogos.Count == 0) { _lista.Children.Add(Pecas.Texto("Nenhum jogo da Steam, Epic ou Riot encontrado.")); return; }

        _escolhido = jogos.Select(j => j.Jogo).FirstOrDefault(j => j == _escolhido) ?? jogos[0].Jogo;
        foreach (var (jogo, ajusta) in jogos)
        {
            var item = new RadioButton
            {
                Style = Pecas.Estilo("Lateral"), GroupName = "Jogos", Margin = new Thickness(0, 1, 8, 1), ToolTip = jogo.Nome,
                Content = new TextBlock { Text = jogo.Nome, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 150 },
                Tag = ajusta ? "" : "", IsChecked = jogo == _escolhido,
            };
            item.Checked += (_, _) => { _escolhido = jogo; _recado = ""; _nivel = null; Detalhar(); };
            _lista.Children.Add(item);
        }
        Detalhar();
    }

    private void Detalhar()
    {
        _detalhe.Children.Clear();
        if (_escolhido is not { } jogo) return;

        var jogar = Pecas.Botao("Jogar", () => { }, forte: false);
        jogar.IsEnabled = jogo.Abrir != null;
        jogar.Click += async (_, _) =>
        {
            if (_app == null) return;
            jogar.IsEnabled = false;
            try { _recado = await _app.Jogar(jogo); }
            catch (Exception e) { _recado = "Não consegui abrir: " + e.Message; }
            Detalhar();
        };
        var cabeca = new DockPanel();
        DockPanel.SetDock(jogar, Dock.Right);
        cabeca.Children.Add(jogar);
        var nome = new StackPanel();
        nome.Children.Add(new TextBlock { Text = jogo.Nome, FontSize = 16, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
        nome.Children.Add(Pecas.Texto(jogo.Loja + " · " + jogo.Pasta));
        cabeca.Children.Add(nome);
        _detalhe.Children.Add(cabeca);
        if (_recado.Length > 0) _detalhe.Children.Add(new TextBlock { Text = _recado, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 0) });

        try
        {
            if (AjusteDeJogo.Localizar(jogo) is not { } ajuste)
            {
                var aviso = Pecas.Texto("Ainda não sei ler as opções deste jogo. Por enquanto: League of Legends, VALORANT e jogos feitos " +
                                        "em Unreal, todos depois de abertos pelo menos uma vez.");
                aviso.Margin = new Thickness(0, 16, 0, 0);
                _detalhe.Children.Add(aviso);
                return;
            }
            MontarAjuste(jogo, ajuste);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _detalhe.Children.Add(Pecas.Texto("Não consegui ler as opções: " + e.Message));
        }
    }

    private void MontarAjuste(Jogo jogo, AjusteDeJogo ajuste)
    {
        var maquina = _maquina ??= Maquina.Ler();
        var recomendacao = maquina.Recomendar();
        int nivel = _nivel ?? recomendacao.Nivel;
        var opcoes = ajuste.Comparar(nivel);
        int mudam = opcoes.Count(o => o.Muda);

        var controle = new StackPanel();
        controle.Children.Add(new TextBlock
        {
            Text = AjusteDeJogo.Niveis[nivel] + (nivel == recomendacao.Nivel ? " · recomendado para este PC" : ""),
            FontSize = 14, FontWeight = FontWeights.SemiBold,
        });
        var porque = Pecas.Texto(maquina.Descrever() + "\nRecomendado: " + AjusteDeJogo.Niveis[recomendacao.Nivel] +
                                 (recomendacao.Limite == null ? "." : $", segurado por {recomendacao.Limite}."));
        porque.Margin = new Thickness(0, 6, 0, 0);
        controle.Children.Add(porque);
        var barra = new Slider
        {
            Minimum = 0, Maximum = AjusteDeJogo.Niveis.Length - 1, Value = nivel, TickFrequency = 1, IsSnapToTickEnabled = true,
            Margin = new Thickness(0, 8, 0, 4),
        };
        barra.ValueChanged += (_, e) =>
        {
            _nivel = (int)Math.Round(e.NewValue);
            // Redesenha depois do evento, para não trocar o controle debaixo do próprio clique.
            Dispatcher.BeginInvoke(() => { Detalhar(); FocarBarra(); });
        };
        controle.Children.Add(barra);
        var pontas = new DockPanel();
        var qualidade = Pecas.Texto("Qualidade");
        DockPanel.SetDock(qualidade, Dock.Right);
        pontas.Children.Add(qualidade);
        pontas.Children.Add(Pecas.Texto("Desempenho"));
        controle.Children.Add(pontas);

        var aplicar = Pecas.Botao(mudam == 0 ? "Já está assim" : $"Otimizar ({mudam})", () => Mexer(jogo, () =>
        {
            int n = ajuste.Aplicar(nivel);
            return $"{n} opção(ões) alteradas. Valem na próxima vez que o jogo abrir.";
        }), forte: true);
        aplicar.IsEnabled = mudam > 0;
        var desfazer = Pecas.Botao("Voltar como era", () => Mexer(jogo, () => { ajuste.Desfazer(); return "Voltou como era antes do Folga."; }));
        desfazer.Margin = new Thickness(8, 0, 0, 0);
        desfazer.Visibility = ajuste.PodeDesfazer ? Visibility.Visible : Visibility.Collapsed;
        var botoes = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 12, 0, 0) };
        botoes.Children.Add(aplicar);
        botoes.Children.Add(desfazer);
        controle.Children.Add(botoes);
        _detalhe.Children.Add(new Border { Style = Pecas.Estilo("CardBorder"), Margin = new Thickness(0, 14, 0, 14), Child = controle });
        _barra = barra;

        _detalhe.Children.Add(Linha("Opção do jogo", "Como está", "Como vai ficar", cabecalho: true, muda: false));
        foreach (var o in opcoes) _detalhe.Children.Add(Linha(o.Nome, o.AtualTexto, o.NovoTexto, cabecalho: false, muda: o.Muda));
        var nota = Pecas.Texto("A recomendação é uma estimativa pelo hardware, não um teste de desempenho. Arquivo: " + ajuste.Arquivo);
        nota.Margin = new Thickness(0, 10, 0, 0);
        _detalhe.Children.Add(nota);
    }

    private Slider? _barra;

    private void FocarBarra()
    {
        // Mantém o teclado no controle depois de redesenhar.
        if (IsKeyboardFocusWithin || _barra == null) return;
        _barra.Focus();
    }

    private void Mexer(Jogo jogo, Func<string> acao)
    {
        try
        {
            _recado = AjusteDeJogo.Aberto(jogo) is { } processo
                ? $"Feche o jogo (e o cliente dele) antes: {processo} está aberto."
                : acao();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { _recado = "Não consegui gravar: " + e.Message; }
        Detalhar();
    }

    private static Border Linha(string nome, string atual, string novo, bool cabecalho, bool muda)
    {
        var grade = new Grid();
        grade.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.4, GridUnitType.Star) });
        grade.ColumnDefinitions.Add(new ColumnDefinition());
        grade.ColumnDefinitions.Add(new ColumnDefinition());
        string[] textos = [nome, atual, novo];
        for (int i = 0; i < textos.Length; i++)
        {
            var t = new TextBlock
            {
                Text = textos[i], TextWrapping = TextWrapping.Wrap, FontSize = cabecalho ? 12 : 13,
                Foreground = Pecas.Cor(cabecalho ? "Muted" : i == 2 && muda ? "Destaque" : "Fg"),
                FontWeight = cabecalho || (i == 2 && muda) ? FontWeights.SemiBold : FontWeights.Normal,
            };
            Grid.SetColumn(t, i);
            grade.Children.Add(t);
        }
        return new Border
        {
            Child = grade, Padding = new Thickness(0, 7, 0, 7), BorderBrush = Pecas.Cor("Line"), BorderThickness = new Thickness(0, 0, 0, 1),
        };
    }
}

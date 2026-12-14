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
    private readonly TextBlock _resumo = Pecas.Texto("");
    private readonly CheckBox _modo = new() { Content = "Modo jogo: fechar o grupo antes de abrir", Style = Pecas.Estilo("Interruptor") };
    private readonly CheckBox _monitor = new() { Style = Pecas.Estilo("Interruptor") };
    private readonly CheckBox _registrar = new() { Style = Pecas.Estilo("Interruptor") };
    private List<SessaoDeFps> _partidas = [];
    private bool _processoAberto;
    private App? _app;
    private Jogo? _escolhido;
    private int? _nivel; // null = o recomendado para este PC
    private Maquina? _maquina;
    private string _recado = "";
    private (bool Ok, string Texto)? _resultado;

    public PaginaJogos()
    {
        var topo = new StackPanel { Margin = new Thickness(0, 0, 0, 14) };
        topo.Children.Add(Pecas.Titulo("Jogos"));
        topo.Children.Add(_resumo);
        _modo.Margin = new Thickness(0, 6, 0, 8);
        _modo.Click += (_, _) => { if (_app != null) { _app.Config.ModoJogoAoJogar = _modo.IsChecked == true; _app.Config.Salvar(); } };
        topo.Children.Add(_modo);
        _monitor.Margin = new Thickness(0, 0, 0, 8);
        _monitor.Click += (_, _) => _app?.AlternarMonitor();
        topo.Children.Add(_monitor);
        _registrar.Margin = new Thickness(0, 0, 0, 8);
        _registrar.Click += (_, _) =>
        {
            if (_app == null) return;
            _app.Config.RegistrarFps = _registrar.IsChecked == true;
            _app.Config.Salvar();
            _app.LigarRegistroDeFps();
        };
        topo.Children.Add(_registrar);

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
        _monitor.Content = "Overlay do jogo" + (app.Config.AtalhoMonitor.Length > 0 ? $" ({app.Config.AtalhoMonitor})" : "") +
                           (Environment.IsPrivilegedProcess ? "" : " · o FPS precisa de administrador");
        _registrar.Content = "Guardar o FPS médio das partidas" +
                             (app.Config.EnviarTelemetria ? " (vai no envio ao projeto)" : " (fica só neste PC)") +
                             (Environment.IsPrivilegedProcess ? "" : " · precisa de administrador");
        _registrar.IsChecked = app.Config.RegistrarFps;
        app.MonitorMudou -= MarcarMonitor;
        app.MonitorMudou += MarcarMonitor;
        MarcarMonitor();
        await Carregar();
    }

    private void MarcarMonitor() => _monitor.IsChecked = _app?.MonitorLigado == true;

    internal async Task Carregar()
    {
        _maquina ??= await Task.Run(Maquina.Ler);
        _partidas = await Task.Run(() => HistoricoDeFps.Ler());
        var jogos = await Task.Run(() => Jogos.Listar()
            .Select(j => (Jogo: j, AjusteDeJogo.Examinar(j).Estado))
            // Os que dá para ajustar aparecem primeiro, depois os que só precisam ser abertos.
            .OrderBy(j => j.Estado).ToList());
        _lista.Children.Clear();
        int Quantos(EstadoDoJogo e) => jogos.Count(j => j.Estado == e);
        _resumo.Text = $"{Quantos(EstadoDoJogo.Pronto)} prontos para ajustar · {Quantos(EstadoDoJogo.AbraUmaVez)} esperando serem abertos uma vez · " +
                       $"{Quantos(EstadoDoJogo.FormatoProprio) + Quantos(EstadoDoJogo.SemSuporte)} ainda sem suporte";
        if (jogos.Count == 0) { _lista.Children.Add(Pecas.Texto("Nenhum jogo da Steam, Epic ou Riot encontrado.")); return; }

        _escolhido = jogos.Select(j => j.Jogo).FirstOrDefault(j => j == _escolhido) ?? jogos[0].Jogo;
        foreach (var (jogo, estado) in jogos)
        {
            var item = new RadioButton
            {
                Style = Pecas.Estilo("Lateral"), GroupName = "Jogos", Margin = new Thickness(0, 1, 8, 1), ToolTip = jogo.Nome,
                Content = new TextBlock { Text = jogo.Nome, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 150 },
                Tag = estado switch { EstadoDoJogo.Pronto => "\uE9E9", EstadoDoJogo.AbraUmaVez => "\uE823", _ => "\uE7FC" },
                IsChecked = jogo == _escolhido,
            };
            item.Checked += (_, _) => { _escolhido = jogo; _recado = ""; _resultado = null; _nivel = null; Detalhar(); };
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
        MostrarFps(jogo);
        if (_app != null) _detalhe.Children.Add(CartaoProcesso.Criar(_app, jogo, _processoAberto, v => _processoAberto = v));
        _detalhe.Children.Add(new BotaoIa
        {
            Foco = "jogos", Texto = "Perguntar à IA sobre este jogo", Titulo = jogo.Nome, Margin = new Thickness(0, 10, 0, 0),
            Extra = () => SobreOJogo(jogo),
        });

        try
        {
            var exame = AjusteDeJogo.Examinar(jogo);
            if (exame.Ajuste is { } ajuste) { MontarAjuste(jogo, ajuste); return; }

            var aviso = Pecas.Texto(exame.Estado switch
            {
                EstadoDoJogo.AbraUmaVez => "Falta o arquivo de opções, que o jogo só cria quando é aberto. Abra o jogo, entre no menu " +
                                           "de gráficos, feche e clique em Verificar de novo.",
                EstadoDoJogo.FormatoProprio => "Este jogo já foi aberto, mas guarda as opções num formato próprio. Ainda não sei ler.",
                _ when exame.Motor.Length > 0 => $"Jogo feito em {exame.Motor}. Cada um guarda as opções do seu jeito, e este ainda não sei ler.",
                _ => "Ainda não sei ler as opções deste jogo.",
            });
            aviso.Margin = new Thickness(0, 16, 0, 10);
            _detalhe.Children.Add(aviso);
            if (exame.Estado == EstadoDoJogo.AbraUmaVez)
            {
                var deNovo = Pecas.Botao("Verificar de novo", async () => await Carregar());
                deNovo.HorizontalAlignment = System.Windows.HorizontalAlignment.Left;
                _detalhe.Children.Add(deNovo);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _detalhe.Children.Add(Pecas.Texto("Não consegui ler as opções: " + e.Message));
        }
    }

    private void MostrarFps(Jogo jogo)
    {
        if (HistoricoDeFps.Resumir(_partidas, jogo.Nome) is not { } fps) return;
        var tempo = TimeSpan.FromSeconds(fps.Segundos);
        var texto = new StackPanel();
        texto.Children.Add(new TextBlock { Text = $"{fps.FpsMedio:0} FPS em média neste PC", FontSize = 15, FontWeight = FontWeights.SemiBold, Foreground = Pecas.Cor("Destaque") });
        texto.Children.Add(Pecas.Texto($"1% low {fps.Baixo1:0} · {fps.Partidas} partida(s), {(int)tempo.TotalHours} h {tempo.Minutes} min. Inclui menus e depende dos gráficos que você usava."));
        var apagar = new System.Windows.Controls.Button { Content = "Apagar o histórico", Style = Pecas.Estilo("Link"), VerticalAlignment = VerticalAlignment.Top };
        apagar.Click += (_, _) =>
        {
            if (!Dialogo.Perguntar(Window.GetWindow(this)!, "Apagar o histórico de FPS?", "Apaga as médias de todos os jogos.", "Apagar")) return;
            HistoricoDeFps.Apagar();
            _partidas = [];
            Detalhar();
        };
        var linha = new DockPanel();
        DockPanel.SetDock(apagar, Dock.Right);
        linha.Children.Add(apagar);
        linha.Children.Add(texto);
        _detalhe.Children.Add(new Border { Style = Pecas.Estilo("CardBorder"), Margin = new Thickness(0, 14, 0, 0), Child = linha });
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
            _resultado = null;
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
            var pedidas = ajuste.Comparar(nivel).Where(o => o.Muda).ToList();
            ajuste.Aplicar(nivel);
            int faltaram = ajuste.Comparar(nivel).Count(o => o.Muda);
            if (faltaram > 0) return (false, $"{faltaram} de {pedidas.Count} opção(ões) não ficaram como pedido. Abra o jogo uma vez, feche e tente de novo.");
            return (true, $"{pedidas.Count} opção(ões) gravadas e conferidas no arquivo. Valem na próxima vez que o jogo abrir.\n" +
                          string.Join("\n", pedidas.Take(8).Select(o => $"{o.Nome}: {o.AtualTexto} → {o.NovoTexto}")) +
                          (pedidas.Count > 8 ? $"\ne mais {pedidas.Count - 8}." : ""));
        }), forte: true);
        aplicar.IsEnabled = mudam > 0;
        var desfazer = Pecas.Botao("Voltar como era", () => Mexer(jogo, () => { ajuste.Desfazer(); return (true, "Voltou como era antes do Folga."); }));
        desfazer.Margin = new Thickness(8, 0, 0, 0);
        desfazer.Visibility = ajuste.PodeDesfazer ? Visibility.Visible : Visibility.Collapsed;
        var botoes = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 12, 0, 0) };
        botoes.Children.Add(aplicar);
        botoes.Children.Add(desfazer);
        controle.Children.Add(botoes);
        if (_resultado is { } feito)
            controle.Children.Add(new Border
            {
                BorderBrush = Pecas.Cor(feito.Ok ? "Destaque" : "Aviso"), BorderThickness = new Thickness(3, 0, 0, 0),
                Padding = new Thickness(10, 2, 0, 2), Margin = new Thickness(0, 12, 0, 0),
                Child = new TextBlock { Text = (feito.Ok ? "Deu certo. " : "Não deu certo. ") + feito.Texto, TextWrapping = TextWrapping.Wrap },
            });
        _detalhe.Children.Add(new Border { Style = Pecas.Estilo("CardBorder"), Margin = new Thickness(0, 14, 0, 14), Child = controle });
        _barra = barra;

        _detalhe.Children.Add(Linha("Opção do jogo", "Como está", "Como vai ficar", cabecalho: true, muda: false));
        foreach (var o in opcoes) _detalhe.Children.Add(Linha(o.Nome, o.AtualTexto, o.NovoTexto, cabecalho: false, muda: o.Muda));
        var nota = Pecas.Texto("A recomendação é uma estimativa pelo hardware, não um teste de desempenho. " +
                                (ajuste.Motor == MotorDeJogo.Unity ? @"Registro: HKCU\" : "Arquivo: ") + ajuste.Arquivo);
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

    private void Mexer(Jogo jogo, Func<(bool, string)> acao)
    {
        _recado = "";
        try
        {
            _resultado = AjusteDeJogo.Aberto(jogo) is { } processo
                ? (false, $"Feche o jogo (e o cliente dele) antes: {processo} está aberto.")
                : acao();
        }
        catch (Exception e)
        {
            if (e is not (IOException or UnauthorizedAccessException)) Falhas.Registrar(e, "otimizar jogo", jogo.Nome);
            _resultado = (false, "Não consegui gravar: " + e.Message);
        }
        Detalhar();
    }

    private string SobreOJogo(Jogo jogo)
    {
        var texto = new System.Text.StringBuilder($"## Jogo em questão\n{jogo.Nome} ({jogo.Loja}). Responda sobre este jogo.\n");
        if (HistoricoDeFps.Resumir(_partidas, jogo.Nome) is { } fps)
            texto.Append($"Neste PC: média {fps.FpsMedio:0} FPS, 1% low {fps.Baixo1:0}, {fps.Partidas} partida(s).\n");
        try
        {
            if (AjusteDeJogo.Examinar(jogo).Ajuste is { } ajuste && _maquina != null)
            {
                int nivel = _nivel ?? _maquina.Recomendar().Nivel;
                texto.Append($"O Folga consegue ajustar as opções gráficas (aba Jogos). Nível escolhido: {AjusteDeJogo.Niveis[nivel]}.\n");
                foreach (var o in ajuste.Comparar(nivel)) texto.Append($"- {o.Nome}: {o.AtualTexto}{(o.Muda ? $" (o Folga propõe {o.NovoTexto})" : "")}\n");
            }
            else texto.Append("O Folga ainda não sabe ler as opções gráficas deste jogo: a pessoa muda no menu do próprio jogo.\n");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { texto.Append("Não deu para ler as opções gráficas.\n"); }
        return texto.ToString();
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

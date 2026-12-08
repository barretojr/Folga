using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Folga.Core;
using Button = System.Windows.Controls.Button;
using CheckBox = System.Windows.Controls.CheckBox;
using FontFamily = System.Windows.Media.FontFamily;
using HorizontalAlignment = System.Windows.HorizontalAlignment;
using Orientation = System.Windows.Controls.Orientation;
using TextBox = System.Windows.Controls.TextBox;

namespace Folga;

/// <summary>
/// Primeira abertura: poucas perguntas, todas puláveis. Nada muda até "Concluir"; fechar ou pular deixa os padrões de sempre.
/// As etapas que não servem a este PC (sem Claude Code, sem servidor do projeto) nem aparecem.
/// </summary>
public sealed class AssistenteInicial : Window
{
    private readonly App _app;
    private readonly Config _config;
    private readonly string? _arquivoDeConfig;
    private readonly ConfiguracaoInicial _escolhas;
    private readonly bool _abriaComWindows;
    private bool _abrirComWindows, _feito;
    private int _atual;

    private readonly List<(string Titulo, Func<UIElement> Montar)> _etapas = [];
    private readonly TextBlock _passo = new() { Style = Pecas.Estilo("Label") };
    private readonly TextBlock _titulo = new() { FontSize = 20, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 14) };
    private readonly ContentControl _corpo = new() { MinHeight = 270 };
    private readonly Button _voltar = new() { Content = "Voltar", Style = Pecas.Estilo("Botao"), Margin = new Thickness(0, 0, 10, 0) };
    private readonly Button _proximo = new() { Style = Pecas.Estilo("BotaoForte"), IsDefault = true };

    /// <param name="arquivoDeConfig">onde gravar; null = o config.json de sempre (só as fotos de teste usam outro)</param>
    public AssistenteInicial(App app, Window? dono = null, Config? config = null, string? arquivoDeConfig = null)
    {
        (_app, _config, _arquivoDeConfig) = (app, config ?? app.Config, arquivoDeConfig);
        _escolhas = new ConfiguracaoInicial(_config);
        _abrirComWindows = _abriaComWindows = App.AbreComWindows;

        _etapas.Add(("Internet", Internet));
        _etapas.Add(("Sensores da CPU e ventoinhas", Sensores));
        if (Ia.AcharClaude() != null) _etapas.Add(("Assistente de IA", Assistente));
        _etapas.Add(("Jogos e abertura", Jogos));
        if (ConfiguracaoInicial.OferecerTelemetria(_config)) _etapas.Add(("Ajudar a melhorar o Folga", Melhorar));

        Owner = dono;
        Title = "Folga";
        Width = 520;
        SizeToContent = SizeToContent.Height;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = dono == null;
        FontFamily = (FontFamily)System.Windows.Application.Current.FindResource("Texto");
        Foreground = Pecas.Cor("Fg");
        WindowStartupLocation = dono == null ? WindowStartupLocation.CenterScreen : WindowStartupLocation.CenterOwner;

        _voltar.Click += (_, _) => Ir(_atual - 1);
        _proximo.Click += (_, _) => { if (_atual == _etapas.Count - 1) Concluir(); else Ir(_atual + 1); };
        var pular = new Button { Content = "Pular configuração", Style = Pecas.Estilo("Link"), VerticalAlignment = VerticalAlignment.Center };
        pular.Click += (_, _) => Close();
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); };
        // Pular, Esc ou fechar: a pergunta não volta a cada abertura. Dá para refazer em Ajustes.
        Closed += (_, _) =>
        {
            if (_feito) return;
            _config.ConfiguracaoInicialFeita = true;
            Gravar();
        };

        var botoes = new Grid();
        botoes.ColumnDefinitions.Add(new ColumnDefinition());
        botoes.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var direita = new StackPanel { Orientation = Orientation.Horizontal };
        direita.Children.Add(_voltar);
        direita.Children.Add(_proximo);
        Grid.SetColumn(direita, 1);
        botoes.Children.Add(pular);
        botoes.Children.Add(direita);

        var corpo = new StackPanel();
        corpo.Children.Add(_passo);
        corpo.Children.Add(_titulo);
        corpo.Children.Add(_corpo);
        corpo.Children.Add(botoes);

        var moldura = new Border
        {
            Background = Pecas.Cor("Card"), BorderBrush = Pecas.Cor("LineStrong"), BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10), Padding = new Thickness(24), Child = corpo,
        };
        moldura.MouseLeftButtonDown += (_, e) => { if (e.ButtonState == MouseButtonState.Pressed) DragMove(); };
        Content = moldura;
        Ir(0);
    }

    public int Etapas => _etapas.Count;

    public void Ir(int etapa)
    {
        _atual = Math.Clamp(etapa, 0, _etapas.Count - 1);
        _passo.Text = $"CONFIGURAÇÃO INICIAL · {_atual + 1} DE {_etapas.Count}";
        _titulo.Text = _etapas[_atual].Titulo;
        _corpo.Content = _etapas[_atual].Montar();
        _voltar.Visibility = _atual == 0 ? Visibility.Hidden : Visibility.Visible;
        _proximo.Content = _atual == _etapas.Count - 1 ? "Concluir" : "Próximo";
    }

    private void Gravar()
    {
        try { _config.Salvar(_arquivoDeConfig); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    private void Concluir()
    {
        bool ligarIa = _escolhas.IaLigada && !_config.IaLigada;
        _escolhas.Aplicar(_config);
        _feito = true;
        Gravar();
        if (_abrirComWindows != _abriaComWindows)
        {
            try { App.AbreComWindows = _abrirComWindows; }
            catch (Exception e) { System.Windows.MessageBox.Show(this, "Não consegui mudar a abertura com o Windows: " + e.Message, "Folga"); }
        }
        Close();
        if (ligarIa) _ = LigarAssistente();
    }

    /// <summary>O mesmo que "Ligar e analisar agora" da aba Assistente.</summary>
    private async Task LigarAssistente()
    {
        var analise = _app.PerguntarIaAsync(RelatorioParaIa.FocoDe("geral"));
        try { await _app.ConectarAsIas(); }
        catch (Exception e) { Falhas.Registrar(e, "configuração inicial", ""); }
        await analise;
    }

    // ----- etapas -----

    private UIElement Internet()
    {
        var tudo = new StackPanel();
        var intro = Pecas.Texto($"{_etapas.Count} perguntas rápidas. Dá para mudar tudo depois em Ajustes. O que já vem ligado mantém o Folga atualizado sozinho.");
        intro.Margin = new Thickness(0, 0, 0, 16);
        tudo.Children.Add(intro);

        var consultar = Chave("Consultar a internet sozinho",
            "O Folga pergunta ao GitHub se há versão nova e à NVIDIA ou AMD qual o driver mais novo da sua placa de vídeo. Esses sites veem o seu endereço IP.",
            _escolhas.Internet, v => _escolhas.Internet = v, out var caixaInternet);
        var atualizar = Chave("Atualizar sozinho quando o Folga abrir",
            "Baixa a versão nova, confere o arquivo e reinstala. Só funciona com a consulta ligada.",
            _escolhas.AtualizarAoAbrir, v => _escolhas.AtualizarAoAbrir = v, out var caixaAtualizar);
        var semAtrapalhar = Chave("Instalar versão nova sozinho, sem atrapalhar",
            "Com o Folga na bandeja e sem jogo, gravação ou teste em andamento. É assim que as correções chegam sem você precisar fazer nada.",
            _escolhas.InstalarSemAtrapalhar, v => _escolhas.InstalarSemAtrapalhar = v, out var caixaSemAtrapalhar);
        void Depende() => caixaAtualizar.IsEnabled = caixaSemAtrapalhar.IsEnabled = _escolhas.Internet;
        Depende();
        caixaInternet.Checked += (_, _) => Depende();
        caixaInternet.Unchecked += (_, _) => Depende();
        tudo.Children.Add(consultar);
        tudo.Children.Add(atualizar);
        tudo.Children.Add(semAtrapalhar);
        return tudo;
    }

    private UIElement Sensores()
    {
        var tudo = new StackPanel();
        var texto = Pecas.Texto("Para ler temperatura, consumo e clock da CPU e as ventoinhas, o Folga usa o PawnIO: um programa gratuito de outro autor (namazso.eu), instalado pelo winget. O Windows vai pedir permissão. Sem ele o resto do Folga funciona normalmente.");
        texto.Margin = new Thickness(0, 0, 0, 16);
        tudo.Children.Add(texto);

        var estado = Pecas.Texto("");
        estado.Margin = new Thickness(0, 10, 0, 0);
        if (PawnIo.Instalado()) estado.Text = "O PawnIO já está instalado.";
        else
        {
            Button instalar = null!;
            instalar = Pecas.Botao("Instalar o PawnIO", () => _ = InstalarPawnIo(instalar, estado), forte: true);
            instalar.HorizontalAlignment = HorizontalAlignment.Left;
            tudo.Children.Add(instalar);
        }
        tudo.Children.Add(estado);
        return tudo;
    }

    private async Task InstalarPawnIo(Button botao, TextBlock estado)
    {
        botao.IsEnabled = false;
        estado.Text = "Instalando… pode levar um minuto.";
        try { estado.Text = await _app.InstalarPawnIo(); }
        catch (Exception e) { estado.Text = "Não consegui instalar: " + e.Message; }
        botao.IsEnabled = !PawnIo.Instalado();
    }

    private UIElement Assistente()
    {
        var tudo = new StackPanel();
        var ligar = Chave("Ligar o assistente de IA",
            "Ao concluir, o Folga faz a primeira análise e se registra no Claude, Codex e Antigravity que encontrar. Cada análise manda para a empresa da IA as peças, o uso de memória e sensores, os apps mais pesados e os discos, sem o nome do usuário e do computador. Usa o limite do seu plano do Claude.",
            _escolhas.IaLigada, v => _escolhas.IaLigada = v, out var caixaIa);
        var diaria = Chave("Uma análise por dia, sozinha",
            $"Com limite de {_config.IaLimiteDiario} por dia. Desligado, o Folga só analisa quando você pede.",
            _escolhas.IaDiaria, v => _escolhas.IaDiaria = v, out var caixaDiaria);
        caixaDiaria.IsEnabled = _escolhas.IaLigada;
        caixaIa.Checked += (_, _) => caixaDiaria.IsEnabled = true;
        caixaIa.Unchecked += (_, _) => caixaDiaria.IsEnabled = false;
        tudo.Children.Add(ligar);
        tudo.Children.Add(diaria);
        return tudo;
    }

    private UIElement Jogos()
    {
        var tudo = new StackPanel();
        tudo.Children.Add(Chave("Modo jogo",
            "Ao abrir um jogo pelo Folga, fecha antes os apps do seu grupo (você escolhe quais na aba Memória).",
            _escolhas.ModoJogo, v => _escolhas.ModoJogo = v, out _));
        tudo.Children.Add(Chave("Guardar o FPS médio das partidas",
            "Nome do jogo, tempo, FPS e peças do PC ficam só neste computador, na pasta do Folga em AppData. Nada é enviado.",
            _escolhas.RegistrarFps, v => _escolhas.RegistrarFps = v, out _));
        tudo.Children.Add(Chave("Abrir o Folga quando o Windows ligar",
            $"Fica na bandeja, e é ele aberto que recebe as atualizações. Você abre o painel a qualquer hora com {_config.AtalhoPainel}.",
            _abrirComWindows, v => _abrirComWindows = v, out _));
        return tudo;
    }

    private UIElement Melhorar()
    {
        var tudo = new StackPanel();
        tudo.Children.Add(Chave("Enviar relatórios de erro e o modelo das peças",
            "Envia ao servidor do projeto os relatórios de erro (sem nome de usuário nem do computador), o modelo da placa de vídeo, memória, threads e resolução, a versão do Folga e do Windows e um número sorteado que não é conta nem identifica o PC. Não vão apps, jogos, FPS nem respostas da IA. Dá para desligar quando quiser.",
            _escolhas.EnviarTelemetria, v => _escolhas.EnviarTelemetria = v, out _));

        var previa = new TextBox
        {
            IsReadOnly = true, FontFamily = new FontFamily("Consolas"), FontSize = 12, MaxHeight = 130, Visibility = Visibility.Collapsed,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Margin = new Thickness(0, 8, 0, 0),
        };
        var ver = new Button { Content = "Ver o que seria enviado", Style = Pecas.Estilo("Link"), HorizontalAlignment = HorizontalAlignment.Left };
        ver.Click += async (_, _) =>
        {
            previa.Text = await ExemploDoEnvio();
            previa.Visibility = Visibility.Visible;
        };
        tudo.Children.Add(ver);
        tudo.Children.Add(previa);
        return tudo;
    }

    /// <summary>O pacote de verdade, só que com um número de instalação de mentira: o real só nasce se a pessoa ligar.</summary>
    private static async Task<string> ExemploDoEnvio()
    {
        try
        {
            var maquina = await Task.Run(Maquina.Ler);
            return Telemetria.Previa(Telemetria.Montar(new Config(), maquina, App.Versao));
        }
        catch (Exception e) { return "Não consegui montar o exemplo: " + e.Message; }
    }

    private static StackPanel Chave(string texto, string detalhe, bool ligado, Action<bool> mudou, out CheckBox caixa)
    {
        var chave = new CheckBox { Content = texto, IsChecked = ligado, Style = Pecas.Estilo("Interruptor") };
        // Checked/Unchecked em vez de Click: leitor de tela liga o interruptor sem clicar.
        chave.Checked += (_, _) => mudou(true);
        chave.Unchecked += (_, _) => mudou(false);
        var linha = new StackPanel { Margin = new Thickness(0, 0, 0, 16) };
        linha.Children.Add(chave);
        var explica = Pecas.Texto(detalhe);
        explica.Margin = new Thickness(44, 3, 0, 0);
        linha.Children.Add(explica);
        caixa = chave;
        return linha;
    }
}

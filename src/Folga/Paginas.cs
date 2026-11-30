// Páginas Sensores, Jogos e Otimizar, montadas em código com os estilos do tema.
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

    public static TextBlock Titulo(string t) => new() { Text = t, FontSize = 22, FontWeight = FontWeights.SemiBold };
    public static TextBlock Texto(string t) => new() { Text = t, Style = Estilo("Apagado") };
    public static TextBlock Secao(string t) => new() { Text = t.ToUpperInvariant(), Style = Estilo("Label"), Margin = new Thickness(2, 14, 0, 8) };

    public static Button Botao(string t, Action acao, bool forte = false)
    {
        var b = new Button { Content = t, Style = Estilo(forte ? "BotaoForte" : "Botao"), VerticalAlignment = VerticalAlignment.Center };
        b.Click += (_, _) => acao();
        return b;
    }

    /// <summary>Cartão com título, explicação e um controle à direita.</summary>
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
            Child = painel, Background = Cor("Panel"), BorderBrush = Cor("Line"), BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12), Padding = new Thickness(14, 10, 14, 10), Margin = new Thickness(0, 0, 6, 6),
        };
    }

    public static ScrollViewer Rolagem(UIElement conteudo) => new() { Content = conteudo, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
}

public sealed class PaginaSensores : System.Windows.Controls.UserControl
{
    private readonly DispatcherTimer _relogio = new() { Interval = TimeSpan.FromSeconds(2) };
    private readonly System.Windows.Controls.Primitives.UniformGrid _cartoes = new() { Columns = 4 };
    private readonly StackPanel _lista = new();
    private readonly TextBlock _status = Pecas.Texto("Detectando o hardware…");
    private App? _app;
    private bool _lendo;

    public PaginaSensores()
    {
        var tudo = new StackPanel();
        tudo.Children.Add(Pecas.Titulo("Sensores do PC"));
        tudo.Children.Add(_status);
        tudo.Children.Add(_cartoes);
        tudo.Children.Add(new Expander { Header = "Todos os sensores", Foreground = Pecas.Cor("Fg"), Content = _lista, Margin = new Thickness(0, 12, 0, 0) });
        Content = Pecas.Rolagem(tudo);
        _relogio.Tick += async (_, _) => await Atualizar();
        IsVisibleChanged += (_, _) => { if (!IsVisible) _relogio.Stop(); };
        Unloaded += (_, _) => _relogio.Stop();
    }

    public async void Mostrar(App app)
    {
        _app = app;
        _relogio.Start();
        await Atualizar();
    }

    internal async Task Atualizar()
    {
        if (_app == null || _lendo) return;
        _lendo = true;
        try
        {
            var app = _app;
            var (r, tudo) = await Task.Run(app.Sensores.Ler);
            var m = Memoria.Ler();
            var fps = app.Quadros.PrimeiroPlano();
            _cartoes.Children.Clear();
            Cartao("CPU TEMPERATURA", r.CpuTemp, "°C", 100);
            Cartao("CPU USO", r.CpuUso, "%", 100);
            Cartao("CPU CONSUMO", r.CpuWatts, " W", 150);
            Cartao("CPU CLOCK", r.CpuMhz, " MHz", 6000);
            Cartao("GPU TEMPERATURA", r.GpuTemp, "°C", 100);
            Cartao("GPU USO", r.GpuUso, "%", 100);
            Cartao("GPU CONSUMO", r.GpuWatts, " W", 250);
            Cartao("VRAM", r.VramUsadaMb / 1024, " GB", (r.VramTotalMb ?? 8192) / 1024, "0.0");
            Cartao("RAM", (float)(m.FracaoUso * 100), "%", 100);
            Cartao("DISCO", r.DiscoTemp, "°C", 80);
            Cartao("VENTOINHA", r.FanRpm, " RPM", 3000);
            Cartao("FPS", fps == null ? null : (float)fps.Atual, "", 240);
            _status.Text = r.CpuTemp == null && !Environment.IsPrivilegedProcess
                ? "Temperatura e consumo da CPU e o FPS só aparecem como administrador (versão instalada)."
                : r.CpuTemp == null ? "Sem temperatura da CPU: instale o driver PawnIO (winget install namazso.PawnIO)."
                : $"{tudo.Count} sensores, atualizando a cada 2 s.";
            if (_lista.IsVisible)
            {
                _lista.Children.Clear();
                foreach (var g in tudo.GroupBy(l => l.Hardware))
                {
                    _lista.Children.Add(Pecas.Secao(g.Key));
                    _lista.Children.Add(Pecas.Texto(string.Join("\n", g.Select(l => $"{l.Tipo}  ·  {l.Nome}: {l.Valor:0.#}"))));
                }
            }
        }
        catch (Exception e) { _status.Text = "Sensores indisponíveis: " + e.Message; }
        finally { _lendo = false; }
    }

    private void Cartao(string rotulo, float? valor, string unidade, float maximo, string formato = "0")
    {
        var p = new StackPanel();
        p.Children.Add(new TextBlock { Text = rotulo, Style = Pecas.Estilo("Label") });
        p.Children.Add(new TextBlock { Text = valor is { } v ? v.ToString(formato) + unidade : "--", Style = Pecas.Estilo("Big") });
        p.Children.Add(new System.Windows.Controls.ProgressBar
        {
            Style = Pecas.Estilo("Barra"), Value = Math.Clamp((valor ?? 0) / Math.Max(1, maximo), 0, 1), Margin = new Thickness(0, 10, 0, 0),
        });
        _cartoes.Children.Add(new Border { Style = Pecas.Estilo("CardBorder"), Padding = new Thickness(14), Margin = new Thickness(0, 10, 10, 0), Child = p });
    }
}

public sealed class PaginaJogos : System.Windows.Controls.UserControl
{
    private readonly StackPanel _lista = new();
    private readonly TextBlock _status = Pecas.Texto("");
    private readonly TextBlock _rede = Pecas.Texto("Testa latência, variação e perda até a internet.");
    private readonly CheckBox _modo = new() { Content = "Modo jogo: fechar o grupo antes de abrir (poupa o launcher do jogo)" };
    private App? _app;

    public PaginaJogos()
    {
        var tudo = new StackPanel();
        tudo.Children.Add(Pecas.Titulo("Jogos"));
        _modo.Margin = new Thickness(0, 8, 0, 4);
        _modo.Click += (_, _) => { if (_app != null) { _app.Config.ModoJogoAoJogar = _modo.IsChecked == true; _app.Config.Salvar(); } };
        tudo.Children.Add(_modo);
        tudo.Children.Add(_status);
        tudo.Children.Add(Pecas.Secao("Rede"));
        var testar = Pecas.Botao("Testar ping", () => { });
        testar.Click += async (_, _) =>
        {
            testar.IsEnabled = false;
            _rede.Text = "Testando…";
            var r = await Jogos.TestarRede();
            _rede.Text = r.PerdaPorcento == 100 ? "Sem resposta." : $"Ping {r.MediaMs:0} ms · variação {r.VariacaoMs:0.#} ms · perda {r.PerdaPorcento}%";
            testar.IsEnabled = true;
        };
        var painel = new DockPanel();
        DockPanel.SetDock(testar, Dock.Right);
        painel.Children.Add(testar);
        painel.Children.Add(_rede);
        tudo.Children.Add(painel);
        tudo.Children.Add(Pecas.Secao("Instalados"));
        tudo.Children.Add(_lista);
        Content = Pecas.Rolagem(tudo);
    }

    public async void Mostrar(App app)
    {
        _app = app;
        _modo.IsChecked = app.Config.ModoJogoAoJogar;
        await Carregar();
    }

    internal async Task Carregar()
    {
        var jogos = await Task.Run(Jogos.Listar);
        _lista.Children.Clear();
        foreach (var j in jogos)
        {
            var jogar = Pecas.Botao("Jogar", () => { }, forte: true);
            jogar.IsEnabled = j.Abrir != null;
            jogar.Click += async (_, _) =>
            {
                if (_app == null) return;
                jogar.IsEnabled = false;
                try { _status.Text = await _app.Jogar(j); }
                catch (Exception e) { _status.Text = "Não consegui abrir: " + e.Message; }
                jogar.IsEnabled = true;
            };
            _lista.Children.Add(Pecas.Linha(j.Nome, $"{j.Loja} · {j.Pasta}", jogar));
        }
        if (jogos.Count == 0) _lista.Children.Add(Pecas.Texto("Nenhum jogo da Steam, Epic ou Riot encontrado."));
    }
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

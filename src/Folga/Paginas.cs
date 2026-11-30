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

public sealed class PaginaSensores : System.Windows.Controls.UserControl
{
    private readonly DispatcherTimer _relogio = new() { Interval = TimeSpan.FromSeconds(2) };
    private readonly System.Windows.Controls.Primitives.UniformGrid _blocos = new() { Columns = 3, Margin = new Thickness(0, 14, 0, 0) };
    private readonly StackPanel _lista = new();
    private readonly TextBlock _status = Pecas.Texto("Detectando o hardware…");
    private App? _app;
    private bool _lendo;

    public PaginaSensores()
    {
        var tudo = new StackPanel();
        tudo.Children.Add(Pecas.Titulo("Sensores do PC"));
        tudo.Children.Add(_status);
        if (!Environment.IsPrivilegedProcess)
        {
            var admin = Pecas.Botao("Reabrir como administrador", () => _app?.ReabrirComoAdministrador(), forte: true);
            admin.HorizontalAlignment = System.Windows.HorizontalAlignment.Left;
            admin.Margin = new Thickness(0, 10, 0, 0);
            tudo.Children.Add(admin);
        }
        tudo.Children.Add(_blocos);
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
            _blocos.Children.Clear();
            Bloco("Processador",
                new("Temperatura", r.CpuTemp, "°C", 100), new("Uso", r.CpuUso, "%", 100),
                new("Consumo", r.CpuWatts, " W", 150), new("Clock", r.CpuMhz, " MHz", 6000));
            Bloco("Placa de vídeo",
                new("Temperatura", r.GpuTemp, "°C", 100), new("Uso", r.GpuUso, "%", 100),
                new("Consumo", r.GpuWatts, " W", 250), new("VRAM", r.VramUsadaMb / 1024, " GB", (r.VramTotalMb ?? 8192) / 1024, "0.0"));
            Bloco("Sistema",
                new("RAM em uso", (float)(m.FracaoUso * 100), "%", 100), new("Disco", r.DiscoTemp, "°C", 80),
                new("Ventoinha", r.FanRpm, " RPM", 3000), new("FPS", fps == null ? null : (float)fps.Atual, "", 240));
            _status.Text = !Environment.IsPrivilegedProcess
                ? "Sem permissão de administrador o Windows não deixa ler temperatura, consumo e clock da CPU, ventoinha, disco e FPS. A versão instalada já abre assim."
                : r.CpuTemp == null ? "Sem temperatura da CPU: instale o driver PawnIO (winget install namazso.PawnIO)."
                : $"{tudo.Count} sensores, atualizando a cada 2 s.";
            if (_lista.IsVisible)
            {
                _lista.Children.Clear();
                // Sem administrador a CPU devolve zeros e valores inventados: melhor não mostrar.
                var confiaveis = Environment.IsPrivilegedProcess ? tudo : tudo.Where(l => l.Valor != 0 && l.Tipo != "Voltage").ToList();
                foreach (var g in confiaveis.GroupBy(l => l.Hardware))
                {
                    _lista.Children.Add(Pecas.Secao(g.Key));
                    _lista.Children.Add(Pecas.Texto(string.Join("\n", g.Select(l => $"{l.Tipo}  ·  {l.Nome}: {l.Valor:0.#}"))));
                }
            }
        }
        catch (Exception e) { _status.Text = "Sensores indisponíveis: " + e.Message; }
        finally { _lendo = false; }
    }

    private sealed record Medida(string Rotulo, float? Valor, string Unidade, float Maximo, string Formato = "0");

    /// <summary>A primeira medida aparece grande; as outras, uma por linha.</summary>
    private void Bloco(string titulo, params Medida[] medidas)
    {
        var p = new StackPanel();
        p.Children.Add(new TextBlock { Text = titulo, Style = Pecas.Estilo("Label") });
        for (int i = 0; i < medidas.Length; i++)
        {
            var m = medidas[i];
            bool bloqueado = m.Valor == null && !Environment.IsPrivilegedProcess;
            var valor = new TextBlock
            {
                Text = m.Valor is { } v ? v.ToString(m.Formato) + m.Unidade : bloqueado ? "só admin" : "--",
                Foreground = Pecas.Cor(m.Valor == null ? "Faint" : "Fg"),
                FontFamily = (FontFamily)System.Windows.Application.Current.FindResource("Titulos"),
                FontSize = i == 0 ? 34 : 14, FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Bottom,
            };
            var rotulo = Pecas.Texto(m.Rotulo);
            rotulo.VerticalAlignment = VerticalAlignment.Bottom;
            rotulo.Margin = new Thickness(0, 0, 0, i == 0 ? 7 : 1);
            var linha = new DockPanel { Margin = new Thickness(0, i == 0 ? 0 : 14, 0, 6) };
            DockPanel.SetDock(valor, Dock.Right);
            linha.Children.Add(valor);
            linha.Children.Add(rotulo);
            p.Children.Add(linha);
            p.Children.Add(new System.Windows.Controls.ProgressBar
            {
                Style = Pecas.Estilo("Barra"), Value = Math.Clamp((m.Valor ?? 0) / Math.Max(1, m.Maximo), 0, 1),
            });
        }
        _blocos.Children.Add(new Border { Style = Pecas.Estilo("CardBorder"), Margin = new Thickness(0, 0, 12, 0), Child = p });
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

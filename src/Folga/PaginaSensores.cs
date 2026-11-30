// Sensores: três cartões com o principal e, em "Todos os sensores", um cartão por peça do PC.
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Folga.Core;
using Button = System.Windows.Controls.Button;
using Orientation = System.Windows.Controls.Orientation;
using RadioButton = System.Windows.Controls.RadioButton;

namespace Folga;

public sealed class PaginaSensores : System.Windows.Controls.UserControl
{
    private static readonly (int Ms, string Nome)[] Intervalos = [(500, "0,5 s"), (1000, "1 s"), (2000, "2 s"), (5000, "5 s")];

    private readonly DispatcherTimer _relogio = new() { Interval = TimeSpan.FromSeconds(2) };
    private readonly System.Windows.Controls.Primitives.UniformGrid _blocos = new() { Columns = 3, Margin = new Thickness(0, 14, 0, 0) };
    private readonly Grid _todos = new();
    private readonly CartaoGargalo _gargalo = new();
    private readonly CartaoPartidas _gravacoes = new();
    private readonly TextBlock _status = Pecas.Texto("Detectando o hardware…");
    private readonly StackPanel _frequencias = new() { Orientation = Orientation.Horizontal };
    private readonly Button _instalar = new()
    {
        Content = "Instalar o PawnIO (sensores da CPU)", Style = Pecas.Estilo("BotaoForte"),
        HorizontalAlignment = System.Windows.HorizontalAlignment.Left, Margin = new Thickness(0, 10, 0, 0),
    };
    // As linhas de "Todos os sensores" são montadas uma vez e só o valor muda: redesenhar tudo a cada meio segundo pisca.
    private readonly List<(TextBlock Valor, System.Windows.Controls.ProgressBar? Barra)> _linhas = [];
    private string _montado = "";
    private App? _app;
    private bool _lendo;

    public PaginaSensores()
    {
        var cabeca = new DockPanel();
        DockPanel.SetDock(_frequencias, Dock.Right);
        _frequencias.VerticalAlignment = VerticalAlignment.Top;
        _frequencias.Children.Add(new TextBlock
        {
            Text = "Atualizar a cada", Style = Pecas.Estilo("Apagado"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0),
        });
        cabeca.Children.Add(_frequencias);
        var titulos = new StackPanel { Margin = new Thickness(0, 0, 12, 0) };
        titulos.Children.Add(Pecas.Titulo("Sensores do PC"));
        titulos.Children.Add(_status);
        cabeca.Children.Add(titulos);

        var tudo = new StackPanel { Margin = new Thickness(0, 0, 12, 0) };
        tudo.Children.Add(cabeca);
        _instalar.Click += async (_, _) =>
        {
            if (_app == null) return;
            _instalar.IsEnabled = false;
            _instalar.Content = "Instalando…";
            string resultado = await _app.InstalarPawnIo();
            _instalar.Content = PawnIo.Instalado() ? resultado : "Tentar instalar o PawnIO de novo";
            _instalar.IsEnabled = !PawnIo.Instalado();
        };
        _instalar.Visibility = PawnIo.Instalado() ? Visibility.Collapsed : Visibility.Visible;
        tudo.Children.Add(_instalar);
        if (!Environment.IsPrivilegedProcess)
        {
            var admin = Pecas.Botao("Reabrir como administrador", () => _app?.ReabrirComoAdministrador(), forte: true);
            admin.HorizontalAlignment = System.Windows.HorizontalAlignment.Left;
            admin.Margin = new Thickness(0, 10, 0, 0);
            tudo.Children.Add(admin);
        }
        tudo.Children.Add(_blocos);
        tudo.Children.Add(_gargalo);
        tudo.Children.Add(_gravacoes);
        var expansor = new Expander { Header = "Todos os sensores", Content = _todos, Margin = new Thickness(0, 12, 0, 0) };
        expansor.Expanded += async (_, _) => await Atualizar();
        tudo.Children.Add(expansor);
        Content = Pecas.Rolagem(tudo);

        _relogio.Tick += async (_, _) => await Atualizar();
        IsVisibleChanged += (_, _) => { if (!IsVisible) _relogio.Stop(); };
        Unloaded += (_, _) => _relogio.Stop();
    }

    public async void Mostrar(App app)
    {
        _app = app;
        MontarFrequencias(app);
        _relogio.Interval = TimeSpan.FromMilliseconds(app.Config.IntervaloSensoresMs);
        _relogio.Start();
        await Atualizar();
    }

    private void MontarFrequencias(App app)
    {
        if (_frequencias.Children.Count > 1) return;
        foreach (var (ms, nome) in Intervalos)
        {
            var botao = new RadioButton
            {
                Content = nome, Style = Pecas.Estilo("Segmento"), GroupName = "Frequencia", IsChecked = ms == app.Config.IntervaloSensoresMs,
            };
            botao.Checked += (_, _) =>
            {
                app.Config.IntervaloSensoresMs = ms;
                app.Config.Salvar();
                _relogio.Interval = TimeSpan.FromMilliseconds(ms);
            };
            _frequencias.Children.Add(botao);
        }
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
            _gargalo.Mostrar(app);
            _gravacoes.Mostrar(app);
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
            string cada = Intervalos.FirstOrDefault(i => i.Ms == app.Config.IntervaloSensoresMs).Nome ?? "2 s";
            _status.Text = !Environment.IsPrivilegedProcess
                ? "Sem permissão de administrador o Windows não deixa ler temperatura, consumo e clock da CPU, ventoinha, disco e FPS. A versão instalada já abre assim."
                : !PawnIo.Instalado() ? "Falta o driver PawnIO: sem ele não há temperatura, consumo e clock da CPU nem ventoinhas."
                : r.CpuTemp == null ? "O processador não informou a temperatura."
                : $"{tudo.Count} sensores, atualizando a cada {cada}.";
            if (_todos.IsVisible) MostrarTodos(tudo);
        }
        catch (Exception e) { _status.Text = "Sensores indisponíveis: " + e.Message; }
        finally { _lendo = false; }
    }

    private void MostrarTodos(List<Leitura> tudo)
    {
        // Sem administrador a CPU devolve zeros e valores inventados: melhor não mostrar.
        var leituras = Environment.IsPrivilegedProcess ? tudo : tudo.Where(l => l.Valor != 0 && l.Tipo != "Voltage").ToList();
        var pecas = leituras.GroupBy(l => l.Hardware)
            .Select(g => (Nome: g.Key, Itens: g.OrderBy(l => Medidas.Ordem(l.Tipo)).ToList())).ToList();
        string desenho = string.Join("|", pecas.SelectMany(p => p.Itens.Select(l => p.Nome + l.Tipo + l.Nome)));
        if (desenho != _montado) Montar(pecas);
        _montado = desenho;

        int i = 0;
        foreach (var l in pecas.SelectMany(p => p.Itens))
        {
            var (valor, barra) = _linhas[i++];
            valor.Text = Medidas.Formatar(l.Tipo, l.Valor);
            if (barra != null) barra.Value = Medidas.Fracao(l.Tipo, l.Valor) ?? 0;
        }
    }

    private void Montar(List<(string Nome, List<Leitura> Itens)> pecas)
    {
        _todos.Children.Clear();
        _todos.ColumnDefinitions.Clear();
        _linhas.Clear();
        const int colunas = 3;
        var pilhas = new StackPanel[colunas];
        var alturas = new int[colunas];
        for (int c = 0; c < colunas; c++)
        {
            _todos.ColumnDefinitions.Add(new ColumnDefinition());
            Grid.SetColumn(pilhas[c] = new StackPanel { Margin = new Thickness(0, 0, c == colunas - 1 ? 0 : 12, 0) }, c);
            _todos.Children.Add(pilhas[c]);
        }

        foreach (var (nome, itens) in pecas)
        {
            var cartao = new StackPanel();
            cartao.Children.Add(new TextBlock { Text = nome.Trim() switch { "Total Memory" => "Memória RAM", "Virtual Memory" => "Memória virtual", var n => n }, FontSize = 13.5, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
            string tipo = "";
            foreach (var l in itens)
            {
                if (l.Tipo != tipo)
                {
                    tipo = l.Tipo;
                    cartao.Children.Add(new TextBlock { Text = Medidas.NomeDoTipo(tipo), Style = Pecas.Estilo("Label"), Margin = new Thickness(0, 14, 0, 4) });
                }
                var valor = new TextBlock { FontSize = 12.5, FontWeight = FontWeights.SemiBold };
                var rotulo = Pecas.Texto(l.Nome);
                rotulo.TextWrapping = TextWrapping.NoWrap;
                rotulo.TextTrimming = TextTrimming.CharacterEllipsis;
                rotulo.ToolTip = l.Nome;
                var linha = new DockPanel { Margin = new Thickness(0, 4, 0, 2) };
                DockPanel.SetDock(valor, Dock.Right);
                linha.Children.Add(valor);
                linha.Children.Add(rotulo);
                cartao.Children.Add(linha);
                System.Windows.Controls.ProgressBar? barra = null;
                if (Medidas.Fracao(l.Tipo, l.Valor) != null)
                    cartao.Children.Add(barra = new System.Windows.Controls.ProgressBar { Style = Pecas.Estilo("Barra"), Height = 2 });
                _linhas.Add((valor, barra));
            }
            // Vai para a coluna mais curta. As linhas são preenchidas na ordem das peças, não das colunas.
            int menor = Array.IndexOf(alturas, alturas.Min());
            alturas[menor] += itens.Count + 4;
            pilhas[menor].Children.Add(new Border { Style = Pecas.Estilo("CardBorder"), Margin = new Thickness(0, 0, 0, 12), Child = cartao });
        }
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
                FontSize = i > 0 ? 14 : m.Valor == null ? 22 : 34, FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Bottom,
            };
            var rotulo = Pecas.Texto(m.Rotulo);
            rotulo.VerticalAlignment = VerticalAlignment.Bottom;
            rotulo.Margin = new Thickness(0, 0, 0, i == 0 ? 7 : 1);
            var linha = new DockPanel { Margin = new Thickness(0, i == 0 ? 0 : 14, 0, 6), MinHeight = i == 0 ? 46 : 0 };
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

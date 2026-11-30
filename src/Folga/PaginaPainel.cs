using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Folga.Core;
using Brush = System.Windows.Media.Brush;
using Button = System.Windows.Controls.Button;
using Color = System.Windows.Media.Color;
using ComboBox = System.Windows.Controls.ComboBox;
using DataObject = System.Windows.DataObject;
using DragDropEffects = System.Windows.DragDropEffects;
using DragEventArgs = System.Windows.DragEventArgs;
using MouseEventArgs = System.Windows.Input.MouseEventArgs;
using Orientation = System.Windows.Controls.Orientation;
using Point = System.Windows.Point;

namespace Folga;

public sealed class PaginaPainel : System.Windows.Controls.UserControl
{
    private static readonly (string Nome, Color Cor)[] Cores =
    [
        ("Verde", Color.FromRgb(0x74, 0xD9, 0x9F)), ("Azul", Color.FromRgb(0x6C, 0xB6, 0xF2)),
        ("Amarelo", Color.FromRgb(0xE5, 0xA5, 0x44)), ("Rosa", Color.FromRgb(0xE8, 0x7F, 0xB0)), ("Branco", Color.FromRgb(0xEC, 0xEF, 0xEC)),
    ];

    private readonly DispatcherTimer _relogio = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly WrapPanel _blocos = new();
    private readonly List<(BlocoDoPainel Bloco, Desenho Desenho)> _desenhos = [];
    private readonly TextBlock _status = Pecas.Texto("Arraste um bloco para mudar de lugar.");
    private readonly ComboBox _nova = new() { Width = 230, MaxDropDownHeight = 320 };
    private readonly Button _editar;
    private readonly StackPanel _adicionar = new() { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 12), Visibility = Visibility.Collapsed };
    private App? _app;
    private bool _editando, _lendo;
    private Point _clique;

    public PaginaPainel()
    {
        var cabeca = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
        _editar = Pecas.Botao("Personalizar", () => Editar(!_editando));
        _editar.VerticalAlignment = VerticalAlignment.Top;
        DockPanel.SetDock(_editar, Dock.Right);
        cabeca.Children.Add(_editar);
        var titulos = new StackPanel();
        titulos.Children.Add(Pecas.Titulo("Painel"));
        titulos.Children.Add(_status);
        cabeca.Children.Add(titulos);

        _nova.ItemsSource = Painel.Medidores.Select(m => m.Nome).ToList();
        _nova.SelectedIndex = 0;
        _adicionar.Children.Add(_nova);
        var por = Pecas.Botao("Adicionar bloco", () =>
        {
            _app?.Config.BlocosDoPainel.Add(new BlocoDoPainel { Medida = Painel.Medidores[_nova.SelectedIndex].Id });
            Mudou();
        }, forte: true);
        por.Margin = new Thickness(8, 0, 0, 0);
        _adicionar.Children.Add(por);
        var padrao = Pecas.Botao("Voltar ao padrão", () =>
        {
            if (_app == null) return;
            _app.Config.BlocosDoPainel = Painel.Padrao();
            Mudou();
        });
        padrao.Margin = new Thickness(8, 0, 0, 0);
        _adicionar.Children.Add(padrao);

        var tudo = new StackPanel { Margin = new Thickness(0, 0, 2, 0) };
        tudo.Children.Add(cabeca);
        tudo.Children.Add(_adicionar);
        tudo.Children.Add(_blocos);
        Content = Pecas.Rolagem(tudo);

        _relogio.Tick += async (_, _) => await Atualizar();
        IsVisibleChanged += (_, _) => { if (!IsVisible) _relogio.Stop(); };
        Unloaded += (_, _) => _relogio.Stop();
    }

    public async void Mostrar(App app)
    {
        _app = app;
        if (_desenhos.Count != app.Config.BlocosDoPainel.Count) Montar();
        _relogio.Start();
        await Atualizar();
    }

    internal void Editar(bool ligar)
    {
        _editando = ligar;
        _editar.Content = ligar ? "Pronto" : "Personalizar";
        _adicionar.Visibility = ligar ? Visibility.Visible : Visibility.Collapsed;
        Montar();
        _ = Atualizar();
    }

    private void Mudou()
    {
        _app?.Config.Salvar();
        Montar();
        _ = Atualizar();
    }

    private void Montar()
    {
        if (_app == null) return;
        var antigos = _desenhos.ToDictionary(d => d.Bloco, d => d.Desenho);
        foreach (var d in antigos.Values) (d.Parent as System.Windows.Controls.Panel)?.Children.Remove(d);
        _desenhos.Clear();
        _blocos.Children.Clear();

        foreach (var bloco in _app.Config.BlocosDoPainel.Where(b => Painel.Achar(b.Medida) != null))
        {
            var desenho = antigos.GetValueOrDefault(bloco) ?? new Desenho();
            desenho.Estilo = bloco.Estilo;
            desenho.Cor = new SolidColorBrush(Cores.FirstOrDefault(c => c.Nome == bloco.Cor) is { Nome: not null } achada ? achada.Cor : Cores[0].Cor);
            desenho.InvalidateVisual();
            _desenhos.Add((bloco, desenho));
            _blocos.Children.Add(Cartao(bloco, desenho));
        }
        if (_blocos.Children.Count == 0) _blocos.Children.Add(Pecas.Texto("Nenhum bloco. Use Personalizar para adicionar."));
    }

    private Border Cartao(BlocoDoPainel bloco, Desenho desenho)
    {
        var conteudo = new StackPanel();
        conteudo.Children.Add(new TextBlock { Text = Painel.Achar(bloco.Medida)!.Nome, Style = Pecas.Estilo("Label"), TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 0, 0, 8) });
        conteudo.Children.Add(desenho);

        if (_editando)
        {
            var botoes = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
            void Botao(string texto, Action acao)
            {
                var b = new Button { Content = texto, Style = Pecas.Estilo("Link"), Margin = new Thickness(0, 0, 10, 4) };
                b.Click += (_, _) => { acao(); Mudou(); };
                botoes.Children.Add(b);
            }
            Botao(bloco.Estilo, () => bloco.Estilo = Proximo(Painel.Estilos, bloco.Estilo));
            Botao(bloco.Cor, () => bloco.Cor = Proximo(Cores.Select(c => c.Nome).ToArray(), bloco.Cor));
            Botao(bloco.Largo ? "Estreito" : "Largo", () => bloco.Largo = !bloco.Largo);
            Botao("Tirar", () => _app!.Config.BlocosDoPainel.Remove(bloco));
            conteudo.Children.Add(botoes);
        }

        var cartao = new Border
        {
            Style = Pecas.Estilo("CardBorder"), Child = conteudo, Margin = new Thickness(0, 0, 12, 12),
            Width = bloco.Largo ? 408 : 198, AllowDrop = true, Cursor = System.Windows.Input.Cursors.SizeAll, Tag = bloco,
        };
        cartao.PreviewMouseLeftButtonDown += (_, e) => _clique = e.GetPosition(null);
        cartao.MouseMove += Arrastar;
        cartao.Drop += Soltar;
        return cartao;
    }

    private static string Proximo(string[] opcoes, string atual) => opcoes[(Array.IndexOf(opcoes, atual) + 1) % opcoes.Length];

    private void Arrastar(object origem, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed || origem is not Border { Tag: BlocoDoPainel bloco } cartao) return;
        var agora = e.GetPosition(null);
        if (Math.Abs(agora.X - _clique.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(agora.Y - _clique.Y) < SystemParameters.MinimumVerticalDragDistance) return;
        System.Windows.DragDrop.DoDragDrop(cartao, new DataObject(typeof(BlocoDoPainel), bloco), DragDropEffects.Move);
    }

    private void Soltar(object origem, DragEventArgs e)
    {
        if (_app == null || origem is not Border { Tag: BlocoDoPainel destino } || e.Data.GetData(typeof(BlocoDoPainel)) is not BlocoDoPainel movido) return;
        var lista = _app.Config.BlocosDoPainel;
        Painel.Mover(lista, lista.IndexOf(movido), lista.IndexOf(destino));
        Mudou();
    }

    internal async Task Atualizar()
    {
        if (_app == null || _lendo) return;
        _lendo = true;
        try
        {
            var app = _app;
            bool comFps = _desenhos.Any(d => d.Bloco.Medida == "fps");
            var estado = await Task.Run(() => new EstadoDoPc(app.Sensores.Ler().Resumo, Memoria.Ler(), comFps ? app.Quadros.PrimeiroPlano()?.Atual : null));
            foreach (var (bloco, desenho) in _desenhos)
            {
                var medidor = Painel.Achar(bloco.Medida)!;
                double? valor = medidor.Valor(estado);
                desenho.Mostrar(valor, medidor.Teto(estado, valor), valor is { } v ? Painel.Formatar(medidor, v) : "", medidor.Unidade);
            }
            _status.Text = Environment.IsPrivilegedProcess
                ? _editando ? "Arraste os blocos e use os links de cada um." : "Arraste um bloco para mudar de lugar."
                : "Sem administrador, temperaturas, consumo e FPS ficam em branco.";
        }
        catch (Exception e) { _status.Text = "Sensores indisponíveis: " + e.Message; }
        finally { _lendo = false; }
    }
}

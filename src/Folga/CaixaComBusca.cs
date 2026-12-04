using System.Globalization;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Border = System.Windows.Controls.Border;
using Orientation = System.Windows.Controls.Orientation;
using ScrollViewer = System.Windows.Controls.ScrollViewer;
using TextBox = System.Windows.Controls.TextBox;

namespace Folga;

public sealed record ItemDeBusca(object Valor, string Texto, string Detalhe = "");

public sealed class CaixaComBusca : System.Windows.Controls.UserControl
{
    private readonly TextBox _texto = new() { Padding = new Thickness(9, 6, 28, 6), FontSize = 12.5 };
    private readonly Popup _popup = new() { Placement = PlacementMode.Bottom, AllowsTransparency = true, StaysOpen = false, Focusable = false };
    private readonly StackPanel _linhas = new();
    private readonly ScrollViewer _rolagem;
    private readonly TextBlock _vazio = Pecas.Texto("Nada encontrado.");
    private IReadOnlyList<ItemDeBusca> _itens = [];
    private List<ItemDeBusca> _visiveis = [];
    private ItemDeBusca? _escolhido;
    private int _realce = -1;
    private bool _programatico;

    public CaixaComBusca()
    {
        _vazio.Margin = new Thickness(9, 6, 9, 6);
        _rolagem = new ScrollViewer { Content = _linhas, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = 300 };
        _popup.PlacementTarget = this;
        var moldura = new Border
        {
            Background = Pecas.Cor("Card"), BorderBrush = Pecas.Cor("LineStrong"), BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6), Padding = new Thickness(4), Margin = new Thickness(0, 3, 0, 0), Child = _rolagem,
        };
        moldura.SetBinding(FrameworkElement.MinWidthProperty, new System.Windows.Data.Binding(nameof(ActualWidth)) { Source = this });
        _popup.Child = moldura;

        var seta = new TextBlock
        {
            Text = "", FontFamily = (FontFamily)System.Windows.Application.Current.FindResource("Icons"), FontSize = 10,
            Foreground = Pecas.Cor("Muted"), HorizontalAlignment = System.Windows.HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 10, 0), IsHitTestVisible = false,
        };
        Content = new Grid { Children = { _texto, seta, _popup } };

        _texto.PreviewMouseLeftButtonDown += (_, _) => { if (!_popup.IsOpen) Abrir(todos: true); };
        _texto.GotKeyboardFocus += (_, _) => _texto.SelectAll();
        _texto.TextChanged += (_, _) => { if (!_programatico) Abrir(todos: false); };
        _texto.PreviewKeyDown += Tecla;
        _texto.LostKeyboardFocus += (_, _) => { if (!_popup.IsMouseOver) Fechar(); };
        _popup.Closed += (_, _) => Restaurar();
    }

    public event Action<object?>? Escolheu;

    public object? Escolhido
    {
        get => _escolhido?.Valor;
        set
        {
            _escolhido = _itens.FirstOrDefault(i => Equals(i.Valor, value));
            Restaurar();
        }
    }

    public void Preencher(IEnumerable<ItemDeBusca> itens)
    {
        _itens = itens.ToList();
        _escolhido = null;
        Restaurar();
    }

    private void Restaurar()
    {
        _programatico = true;
        _texto.Text = _escolhido?.Texto ?? "";
        _programatico = false;
    }

    private void Abrir(bool todos)
    {
        string busca = todos ? "" : Normalizar(_texto.Text);
        string[] palavras = busca.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        _visiveis = _itens.Where(i =>
        {
            string alvo = Normalizar(i.Texto + " " + i.Detalhe);
            return palavras.All(p => alvo.Contains(p, StringComparison.Ordinal));
        }).ToList();
        _realce = _visiveis.Count == 0 ? -1 : Math.Max(0, todos ? _visiveis.IndexOf(_escolhido!) : 0);
        Desenhar();
        _popup.IsOpen = true;
        if (_realce >= 0 && todos) Dispatcher.BeginInvoke(() => (_linhas.Children[_realce] as FrameworkElement)?.BringIntoView(), System.Windows.Threading.DispatcherPriority.Loaded);
    }

    private void Fechar() => _popup.IsOpen = false;

    private void Desenhar()
    {
        _linhas.Children.Clear();
        if (_visiveis.Count == 0) { _linhas.Children.Add(_vazio); return; }
        for (int i = 0; i < _visiveis.Count; i++)
        {
            int posicao = i;
            var item = _visiveis[i];
            var conteudo = new StackPanel { Orientation = Orientation.Vertical };
            conteudo.Children.Add(new TextBlock
            {
                Text = item.Texto, FontSize = 12.5,
                Foreground = Pecas.Cor(item == _escolhido ? "Destaque" : "Fg"),
            });
            if (item.Detalhe.Length > 0)
            {
                var detalhe = Pecas.Texto(item.Detalhe);
                detalhe.FontSize = 11;
                conteudo.Children.Add(detalhe);
            }
            var linha = new Border
            {
                Child = conteudo, Padding = new Thickness(9, 5, 9, 5), CornerRadius = new CornerRadius(4), Cursor = System.Windows.Input.Cursors.Hand,
                Background = posicao == _realce ? Pecas.Cor("Hover") : System.Windows.Media.Brushes.Transparent,
            };
            linha.MouseEnter += (_, _) => Realcar(posicao);
            linha.MouseLeftButtonUp += (_, _) => Escolher(posicao);
            _linhas.Children.Add(linha);
        }
    }

    private void Realcar(int posicao)
    {
        if (posicao == _realce || posicao < 0 || posicao >= _linhas.Children.Count) return;
        if (_realce >= 0 && _realce < _linhas.Children.Count) ((Border)_linhas.Children[_realce]).Background = System.Windows.Media.Brushes.Transparent;
        _realce = posicao;
        var linha = (Border)_linhas.Children[posicao];
        linha.Background = Pecas.Cor("Hover");
        linha.BringIntoView();
    }

    private void Escolher(int posicao)
    {
        if (posicao < 0 || posicao >= _visiveis.Count) return;
        _escolhido = _visiveis[posicao];
        Fechar();
        Restaurar();
        Escolheu?.Invoke(_escolhido.Valor);
    }

    private void Tecla(object sender, System.Windows.Input.KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Down when !_popup.IsOpen: Abrir(todos: true); e.Handled = true; break;
            case Key.Down: Realcar(Math.Min(_realce + 1, _visiveis.Count - 1)); e.Handled = true; break;
            case Key.Up: Realcar(Math.Max(_realce - 1, 0)); e.Handled = true; break;
            case Key.Enter when _popup.IsOpen: Escolher(_realce); e.Handled = true; break;
            case Key.Escape when _popup.IsOpen: Fechar(); e.Handled = true; break;
        }
    }

    public static string Normalizar(string texto)
    {
        var sb = new StringBuilder();
        foreach (char c in texto.Normalize(NormalizationForm.FormD))
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) sb.Append(char.ToLowerInvariant(c));
        return sb.ToString();
    }
}

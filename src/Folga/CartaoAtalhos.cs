using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Folga.Core;
using Button = System.Windows.Controls.Button;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using Orientation = System.Windows.Controls.Orientation;
using TextBox = System.Windows.Controls.TextBox;

namespace Folga;

public sealed class CartaoAtalhos : System.Windows.Controls.UserControl
{
    private readonly StackPanel _linhas = new();
    private readonly TextBlock _status = Pecas.Texto("");
    private App? _app;

    public CartaoAtalhos()
    {
        var tudo = new StackPanel();
        tudo.Children.Add(new TextBlock { Text = "Atalhos (clique no campo e aperte a combinação)", Style = Pecas.Estilo("Label") });
        tudo.Children.Add(_linhas);
        _status.Margin = new Thickness(0, 8, 0, 0);
        tudo.Children.Add(_status);
        Content = new Border { Style = Pecas.Estilo("CardBorder"), Margin = new Thickness(0, 0, 0, 12), Child = tudo };
    }

    public void Mostrar(App app)
    {
        _app = app;
        _linhas.Children.Clear();
        foreach (var acao in AtalhosDoApp.Acoes)
        {
            string atual = acao.Ler(app.Config);
            var campo = new TextBox { Width = 160, IsReadOnly = true, Text = atual.Length > 0 ? atual : "sem atalho", VerticalAlignment = VerticalAlignment.Center };
            campo.GotKeyboardFocus += (_, _) => app.PausarAtalhos();
            campo.LostKeyboardFocus += (_, _) => { app.RegistrarAtalhos(); Dispatcher.BeginInvoke(() => Mostrar(app)); };
            campo.PreviewKeyDown += (_, e) => Gravar(acao, e);

            var direita = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            direita.Children.Add(campo);
            Button Link(string texto, string valor)
            {
                var b = new Button { Content = texto, Style = Pecas.Estilo("Link"), Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
                b.Click += (_, _) => Definir(acao, valor);
                return b;
            }
            direita.Children.Add(Link("Padrão", acao.Padrao));
            direita.Children.Add(Link("Desligar", ""));

            string estado = atual.Length == 0 ? "desligado" : app.AtalhoFunciona(acao.Id) ? "funcionando" : "não registrou: outro programa usa";
            _linhas.Children.Add(Pecas.Linha(acao.Nome, $"{acao.Detalhe} · {estado}", direita));
        }
    }

    private void Gravar(AcaoComAtalho acao, KeyEventArgs e)
    {
        var tecla = e.Key == Key.System ? e.SystemKey : e.Key;
        if (tecla == Key.Tab) return;
        e.Handled = true;
        if (tecla is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift
            or Key.LWin or Key.RWin) return;

        uint mods = 0;
        var m = Keyboard.Modifiers;
        if (m.HasFlag(ModifierKeys.Control)) mods |= Atalho.Ctrl;
        if (m.HasFlag(ModifierKeys.Alt)) mods |= Atalho.Alt;
        if (m.HasFlag(ModifierKeys.Shift)) mods |= Atalho.Shift;
        if (m.HasFlag(ModifierKeys.Windows)) mods |= Atalho.Win;

        string texto = new Atalho(mods, (uint)KeyInterop.VirtualKeyFromKey(tecla)).ToString();
        if (!Atalho.Tentar(texto, out _))
        {
            _status.Text = "Use Ctrl, Alt ou Win junto com uma letra, número ou tecla F.";
            return;
        }
        Definir(acao, texto);
    }

    private void Definir(AcaoComAtalho acao, string texto)
    {
        if (_app == null) return;
        if (AtalhosDoApp.QuemUsa(_app.Config, texto, acao.Id) is { } outra)
        {
            _status.Text = $"{texto} já é de \"{outra.Nome}\". Escolha outra combinação.";
            return;
        }
        acao.Guardar(_app.Config, texto);
        _app.Config.Salvar();
        _status.Text = texto.Length > 0 ? "Atalho salvo." : "Atalho desligado.";
        Keyboard.ClearFocus();
        _app.RegistrarAtalhos();
        Mostrar(_app);
    }
}

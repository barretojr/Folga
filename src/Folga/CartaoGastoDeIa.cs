using System.Windows;
using System.Windows.Controls;
using Folga.Core;
using CheckBox = System.Windows.Controls.CheckBox;
using ComboBox = System.Windows.Controls.ComboBox;
using Orientation = System.Windows.Controls.Orientation;

namespace Folga;

public sealed class CartaoGastoDeIa : System.Windows.Controls.UserControl
{
    private static readonly int[] Limites = [1, 3, 5, 10];

    private readonly StackPanel _tudo = new();
    private App? _app;

    public CartaoGastoDeIa() => Content = new Border { Style = Pecas.Estilo("CardBorder"), Margin = new Thickness(0, 0, 0, 12), Child = _tudo };

    public void Mostrar(App app)
    {
        _app = app;
        _tudo.Children.Clear();
        _tudo.Children.Add(new TextBlock { Text = "Assistente de IA: o que roda sozinho e quanto gastou", Style = Pecas.Estilo("Label") });

        var respostas = app.HistoricoDeIa.Ler();
        var g = HistoricoDeIa.Gasto(respostas, DateTime.Now);
        _tudo.Children.Add(new TextBlock { Text = $"Hoje: {g.Hoje} análise(s) · {g.TokensHoje:N0} tokens · US$ {g.DolaresHoje:0.000}", FontSize = 14, FontWeight = FontWeights.SemiBold });
        _tudo.Children.Add(new TextBlock { Text = $"Este mês: {g.NoMes} análise(s) · {g.TokensNoMes:N0} tokens · US$ {g.DolaresNoMes:0.000}", Margin = new Thickness(0, 2, 0, 4) });
        _tudo.Children.Add(Pecas.Texto("O valor em dólar é o preço de tabela informado pelo Claude. Com assinatura, ele conta no limite do plano em vez de virar cobrança. Conta só o que foi pedido pelo Folga."));

        Interruptor("Assistente ligado", app.Config.IaLigada, v => app.Config.IaLigada = v, redesenhar: true);
        if (!app.Config.IaLigada) return;
        Interruptor("Analisar sozinho uma vez por dia", app.Config.IaAutomatica, v => app.Config.IaAutomatica = v);
        Interruptor("Analisar depois de gravar uma partida", app.Config.IaAposPartida, v => app.Config.IaAposPartida = v);

        var modelo = new ComboBox { ItemsSource = Ia.Modelos.Select(m => m.Nome).ToList(), Width = 220 };
        modelo.SelectedIndex = Math.Max(0, Array.FindIndex(Ia.Modelos, m => m.Id == app.Config.IaModelo));
        modelo.SelectionChanged += (_, _) => { app.Config.IaModelo = Ia.Modelos[Math.Max(0, modelo.SelectedIndex)].Id; app.Config.Salvar(); };
        var limite = new ComboBox { ItemsSource = Limites.Select(l => $"até {l} por dia, sozinho").ToList(), Width = 200, Margin = new Thickness(10, 0, 0, 0) };
        limite.SelectedIndex = Math.Max(0, Array.IndexOf(Limites, app.Config.IaLimiteDiario));
        limite.SelectionChanged += (_, _) => { app.Config.IaLimiteDiario = Limites[Math.Max(0, limite.SelectedIndex)]; app.Config.Salvar(); };
        var linha = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0) };
        linha.Children.Add(modelo);
        linha.Children.Add(limite);
        _tudo.Children.Add(linha);
    }

    private void Interruptor(string texto, bool ligado, Action<bool> mudar, bool redesenhar = false)
    {
        var chave = new CheckBox { Content = texto, IsChecked = ligado, Style = Pecas.Estilo("Interruptor"), Margin = new Thickness(0, 10, 0, 0) };
        chave.Click += (_, _) =>
        {
            if (_app == null) return;
            mudar(chave.IsChecked == true);
            _app.Config.Salvar();
            if (redesenhar) Dispatcher.BeginInvoke(() => Mostrar(_app));
        };
        _tudo.Children.Add(chave);
    }
}

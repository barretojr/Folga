// Diagnóstico: o que pode melhorar neste PC, o que já está certo e o que o Folga mudou.
using System.Windows;
using System.Windows.Controls;
using Folga.Core;
using Orientation = System.Windows.Controls.Orientation;

namespace Folga;

public sealed class PaginaDiagnostico : System.Windows.Controls.UserControl
{
    private readonly StackPanel _problemas = new();
    private readonly StackPanel _resto = new();
    private readonly TextBlock _status = Pecas.Texto("");
    private readonly System.Windows.Controls.Button _analisar;
    private App? _app;
    private Action<string> _irPara = _ => { };
    private bool _lendo;

    public PaginaDiagnostico()
    {
        _analisar = Pecas.Botao("Analisar de novo", async () => await Analisar(), forte: true);
        var cabeca = new DockPanel { Margin = new Thickness(0, 0, 0, 14) };
        DockPanel.SetDock(_analisar, Dock.Right);
        cabeca.Children.Add(_analisar);
        var titulos = new StackPanel();
        titulos.Children.Add(Pecas.Titulo("Diagnóstico"));
        titulos.Children.Add(_status);
        cabeca.Children.Add(titulos);

        var tudo = new StackPanel { Margin = new Thickness(0, 0, 12, 0) };
        tudo.Children.Add(cabeca);
        tudo.Children.Add(_problemas);
        tudo.Children.Add(_resto);
        Content = Pecas.Rolagem(tudo);
    }

    public async void Mostrar(App app, Action<string> irPara)
    {
        (_app, _irPara) = (app, irPara);
        await Analisar();
    }

    private async Task Analisar()
    {
        if (_app is not { } app || _lendo) return;
        _lendo = true;
        _analisar.IsEnabled = false;
        _status.Text = "Lendo o computador…";
        try
        {
            var (retrato, mudancas) = await Task.Run(() =>
                (RetratoDoPc.Ler(() => { app.Sensores.Ler(); Thread.Sleep(600); return app.Sensores.Ler().Resumo; }), Mudancas.Listar()));
            Desenhar(retrato, mudancas);
        }
        catch (Exception e) { _status.Text = "Não consegui analisar: " + e.Message; }
        finally { _lendo = false; _analisar.IsEnabled = true; }
    }

    private void Desenhar(RetratoDoPc retrato, List<Mudanca> mudancas)
    {
        var problemas = AnaliseDoPc.Problemas(retrato);
        _status.Text = problemas.Count == 0 ? "Nada pedindo atenção agora. Só lê: nada é mudado aqui."
            : $"{problemas.Count} ponto(s) para olhar. Só lê: nada é mudado aqui.";

        _problemas.Children.Clear();
        foreach (var p in problemas) _problemas.Children.Add(Cartao(p));

        _resto.Children.Clear();
        Lista("Já está certo", AnaliseDoPc.JaEstaCerto(retrato, null));
        Lista("O que falta saber", AnaliseDoPc.FaltaSaber(retrato, null));

        _resto.Children.Add(Pecas.Secao("O que o Folga mudou neste PC"));
        if (mudancas.Count == 0) _resto.Children.Add(Pecas.Texto("Nada que precise desfazer."));
        foreach (var m in mudancas)
        {
            var ir = Pecas.Botao("Ver para desfazer", () => _irPara(m.Aba));
            _resto.Children.Add(Pecas.Linha(m.Titulo, m.Detalhe, ir));
        }

        void Lista(string titulo, List<string> linhas)
        {
            if (linhas.Count == 0) return;
            _resto.Children.Add(Pecas.Secao(titulo));
            foreach (var linha in linhas) _resto.Children.Add(Pecas.Texto("• " + linha));
        }
    }

    private Border Cartao(Problema p)
    {
        var textos = new StackPanel();
        textos.Children.Add(new TextBlock
        {
            Text = p.Gravidade switch { Gravidade.Alta => "IMPORTANTE", Gravidade.Media => "ATENÇÃO", _ => "QUANDO PUDER" },
            FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = Pecas.Cor(p.Gravidade == Gravidade.Baixa ? "Muted" : "Aviso"),
        });
        textos.Children.Add(new TextBlock { Text = p.Titulo, FontSize = 14, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
        textos.Children.Add(Pecas.Texto(p.Evidencia));
        textos.Children.Add(new TextBlock { Text = p.Solucao, FontSize = 12.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0) });
        if (p.Cuidado.Length > 0) textos.Children.Add(Pecas.Texto("Cuidado: " + p.Cuidado));

        var painel = new DockPanel();
        if (p.Aba.Length > 0)
        {
            var ir = Pecas.Botao("Ir para lá", () => _irPara(p.Aba));
            ir.Margin = new Thickness(14, 0, 0, 0);
            DockPanel.SetDock(ir, Dock.Right);
            painel.Children.Add(ir);
        }
        painel.Children.Add(textos);
        return new Border { Style = Pecas.Estilo("CardBorder"), Margin = new Thickness(0, 0, 0, 10), Child = painel };
    }
}

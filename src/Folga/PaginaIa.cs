using System.Windows;
using System.Windows.Controls;
using Folga.Core;
using Button = System.Windows.Controls.Button;
using ComboBox = System.Windows.Controls.ComboBox;

namespace Folga;

public sealed class PaginaIa : System.Windows.Controls.UserControl
{
    private readonly StackPanel _tudo = new() { Margin = new Thickness(0, 0, 12, 0) };
    private App? _app;
    private Action<string> _irPara = _ => { };
    private (string Nome, string Aba)[] _abas = [];
    private int _escolhida = -1;
    private bool _ligando;
    private string _recado = "";

    public PaginaIa()
    {
        Content = Pecas.Rolagem(_tudo);
        Unloaded += (_, _) => { if (_app != null) _app.IaMudou -= Redesenhar; };
    }

    public void Mostrar(App app, Action<string> irPara, IEnumerable<(string Nome, string Aba)> abas)
    {
        (_irPara, _abas) = (irPara, abas.ToArray());
        if (_app != null) _app.IaMudou -= Redesenhar;
        _app = app;
        app.IaMudou += Redesenhar;
        _escolhida = -1;
        Desenhar();
    }

    private void Redesenhar()
    {
        _escolhida = -1;
        Desenhar();
    }

    private void Desenhar()
    {
        if (_app is not { } app) return;
        _tudo.Children.Clear();
        _tudo.Children.Add(Pecas.Titulo("Assistente"));
        var intro = Pecas.Texto("A sua IA analisa o computador e responde aqui, sem terminal. O Folga manda as medições já organizadas, para gastar pouco.");
        intro.Margin = new Thickness(0, 0, 0, 14);
        _tudo.Children.Add(intro);

        if (Ia.AcharClaude() == null)
        {
            _tudo.Children.Add(Pecas.Texto("Não achei o Claude Code neste PC. Hoje é ele que responde aqui dentro: instale pelo site claude.com/claude-code, entre na sua conta e volte a esta aba. Com outra IA, use Ajustes > Inteligência artificial para conectar ou exportar o diagnóstico."));
            return;
        }
        if (!app.Config.IaLigada) { Convite(app); return; }

        var focos = new WrapPanel();
        foreach (var foco in RelatorioParaIa.Focos)
        {
            var botao = Pecas.Botao("Analisar: " + foco.Nome.ToLowerInvariant(), async () => await app.PerguntarIaAsync(foco), forte: foco.Id == "geral");
            botao.Margin = new Thickness(0, 0, 8, 8);
            botao.IsEnabled = app.IaPensando == null;
            focos.Children.Add(botao);
        }
        _tudo.Children.Add(focos);

        if (app.IaPensando is { } pensando)
        {
            _tudo.Children.Add(new TextBlock { Text = $"Analisando: {pensando}. Pode levar até um minuto; pode usar o resto do app.", Foreground = Pecas.Cor("Destaque"), TextWrapping = TextWrapping.Wrap });
            _tudo.Children.Add(new System.Windows.Controls.ProgressBar { IsIndeterminate = true, Height = 3, Margin = new Thickness(0, 8, 0, 8) });
        }
        if (_recado.Length > 0) _tudo.Children.Add(Pecas.Texto(_recado));

        var respostas = app.HistoricoDeIa.Ler();
        respostas.Reverse();
        if (respostas.Count == 0)
        {
            if (app.IaPensando == null) _tudo.Children.Add(Pecas.Texto("Nenhuma análise ainda."));
            return;
        }

        int indice = Math.Clamp(_escolhida, 0, respostas.Count - 1);
        var resposta = respostas[indice];
        var lista = new ComboBox
        {
            ItemsSource = respostas.Select(r => $"{r.Quando:dd/MM HH:mm} · {r.Titulo}{(r.Ok ? "" : " · falhou")}").ToList(),
            SelectedIndex = indice, Width = 320, HorizontalAlignment = System.Windows.HorizontalAlignment.Left, Margin = new Thickness(0, 6, 0, 10),
        };
        lista.SelectionChanged += (_, _) => { _escolhida = lista.SelectedIndex; Dispatcher.BeginInvoke(Desenhar); };
        _tudo.Children.Add(lista);

        var corpo = new StackPanel();
        if (resposta.Ok) corpo.Children.Add(Marcacao.Montar(resposta.Texto));
        else corpo.Children.Add(new TextBlock { Text = "Não deu certo. " + resposta.Texto, TextWrapping = TextWrapping.Wrap, Foreground = Pecas.Cor("Aviso") });
        var rodape = Pecas.Texto(resposta.Ok
            ? $"{resposta.Modelo} · {resposta.Entrada + resposta.Saida:N0} tokens · US$ {resposta.Dolares:0.000} a preço de tabela. A IA pode errar: confira antes de mudar algo."
            : "Confira se o Claude Code abre normalmente e se a conta está conectada.");
        rodape.Margin = new Thickness(0, 12, 0, 0);
        if (resposta.Ok)
        {
            var atalhos = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) };
            foreach (var (nome, aba) in AbasCitadas.De(resposta.Texto, _abas))
            {
                var ir = Pecas.Botao("Ir para " + nome, () => _irPara(aba));
                ir.Margin = new Thickness(0, 0, 8, 8);
                atalhos.Children.Add(ir);
            }
            corpo.Children.Add(atalhos);
        }
        corpo.Children.Add(rodape);
        if (resposta.Ok)
        {
            var copiar = new Button { Content = "Copiar resposta", Style = Pecas.Estilo("Link"), HorizontalAlignment = System.Windows.HorizontalAlignment.Left, Margin = new Thickness(0, 8, 0, 0) };
            copiar.Click += (_, _) =>
            {
                try { System.Windows.Clipboard.SetText(resposta.Texto); }
                catch (System.Runtime.InteropServices.ExternalException) { }
            };
            corpo.Children.Add(copiar);
        }
        _tudo.Children.Add(new Border { Style = Pecas.Estilo("CardBorder"), Child = corpo });

        var gasto = HistoricoDeIa.Gasto(respostas, DateTime.Now);
        var resumo = Pecas.Texto($"Hoje: {gasto.Hoje} análise(s), {gasto.TokensHoje:N0} tokens. No mês: {gasto.NoMes}, US$ {gasto.DolaresNoMes:0.00}. Ligar e desligar em Ajustes.");
        resumo.Margin = new Thickness(0, 10, 0, 0);
        _tudo.Children.Add(resumo);
    }

    private void Convite(App app)
    {
        var texto = new StackPanel();
        texto.Children.Add(new TextBlock { Text = "Ligar o assistente", FontSize = 15, FontWeight = FontWeights.SemiBold });
        var explica = Pecas.Texto("Ao ligar, o Folga faz a primeira análise e se registra no Claude, Codex e Antigravity que encontrar, para você também perguntar por lá.\n\n" +
                                  "Cada análise manda para a empresa dona da IA as peças, o uso de memória e sensores, os apps mais pesados, os discos e o que mais o assunto pedir, sem o nome do usuário e do computador. " +
                                  "Usa a sua conta do Claude: gasta o limite do seu plano ou os seus créditos.");
        explica.Margin = new Thickness(0, 6, 0, 12);
        texto.Children.Add(explica);
        var ligar = Pecas.Botao("Ligar e analisar agora", async () => await Ligar(app), forte: true);
        ligar.HorizontalAlignment = System.Windows.HorizontalAlignment.Left;
        ligar.IsEnabled = !_ligando;
        texto.Children.Add(ligar);
        _tudo.Children.Add(new Border { Style = Pecas.Estilo("CardBorder"), Child = texto });
    }

    private async Task Ligar(App app)
    {
        if (_ligando) return;
        _ligando = true;
        app.Config.IaLigada = true;
        app.Config.Salvar();
        _recado = "Conectando…";
        Desenhar();
        var analise = app.PerguntarIaAsync(RelatorioParaIa.FocoDe("geral"));
        try { _recado = await app.ConectarAsIas(); }
        catch (Exception e) { _recado = "Não consegui conectar as IAs: " + e.Message; }
        _ligando = false;
        Desenhar();
        await analise;
    }
}

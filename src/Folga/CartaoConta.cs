using System.Windows;
using System.Windows.Controls;
using Folga.Core;

namespace Folga;

/// <summary>Conta opcional, para levar as configurações a outro PC. Só mostra e pergunta: quem faz é o <see cref="ServicoDeConta"/>.</summary>
public sealed class CartaoConta : System.Windows.Controls.UserControl
{
    private readonly TextBlock _situacao = Pecas.Texto("");
    private readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) };
    private readonly WrapPanel _botoes = new() { Margin = new Thickness(0, 10, 0, 0) };
    private App? _app;
    private bool _ocupado;

    public CartaoConta()
    {
        var tudo = new StackPanel();
        tudo.Children.Add(new TextBlock { Text = "Conta (opcional)", Style = Pecas.Estilo("Label") });
        tudo.Children.Add(_situacao);
        tudo.Children.Add(_botoes);
        tudo.Children.Add(_status);
        Content = new Border { Style = Pecas.Estilo("CardBorder"), Margin = new Thickness(0, 0, 0, 12), Child = tudo };
        Visibility = Visibility.Collapsed;
    }

    public void Mostrar(App app)
    {
        _app = app;
        Visibility = app.Conta != null ? Visibility.Visible : Visibility.Collapsed;
        _botoes.Children.Clear();
        if (app.Conta is not { } servico) return;
        if (servico.Atual is not { } conta)
        {
            _situacao.Text = "Entre para salvar as otimizações, os atalhos, o overlay e o painel e usar em outro PC. " +
                             "O servidor guarda só o seu nome de exibição e o que você mandar salvar. O Folga funciona igual sem conta.";
            Botao("Entrar com Discord ou Google", () => Entrar(servico), forte: true);
            return;
        }
        _situacao.Text = $"Conectado como {conta.Nome}.";
        Botao("Salvar as configurações deste PC", () => Salvar(servico), forte: true);
        Botao("Aplicar neste PC", () => Aplicar(servico));
        Botao("Sair", () => Sair(servico, apagar: false));
        Botao("Apagar minha conta", () => Sair(servico, apagar: true));
    }

    private void Botao(string texto, Func<Task> acao, bool forte = false)
    {
        var botao = Pecas.Botao(texto, () => _ = Rodar(acao), forte);
        botao.Margin = new Thickness(0, 0, 8, 8);
        _botoes.Children.Add(botao);
    }

    private async Task Rodar(Func<Task> acao)
    {
        if (_ocupado || _app == null) return;
        _ocupado = true;
        _botoes.IsEnabled = false;
        try { await acao(); }
        catch (SessaoEncerradaException e) { _status.Text = e.Message; }
        catch (OperationCanceledException) { _status.Text = "Demorou demais. Tente de novo."; }
        catch (Exception e)
        {
            Falhas.Registrar(e, "conta", "");
            _status.Text = "Não deu certo: " + e.Message;
        }
        finally
        {
            _ocupado = false;
            _botoes.IsEnabled = true;
            // Pela janela, para o nome no menu mudar junto com o cartão.
            (Window.GetWindow(this) as MainWindow)?.MostrarConta();
        }
    }

    private async Task Entrar(ServicoDeConta servico)
    {
        _status.Text = "Continue no navegador. O servidor pode levar um minuto para acordar.";
        using var prazo = new CancellationTokenSource(TimeSpan.FromMinutes(5));
        await servico.Entrar(prazo.Token);
        _status.Text = "Pronto.";
    }

    private async Task Salvar(ServicoDeConta servico)
    {
        _status.Text = "Salvando…";
        int quantas = await servico.Salvar(_app!.Config);
        _status.Text = $"Salvo: {quantas} otimizações e as preferências do Folga.";
    }

    private async Task Aplicar(ServicoDeConta servico)
    {
        _status.Text = "Buscando…";
        if (await servico.Preparar(Environment.IsPrivilegedProcess) is not { } plano) { _status.Text = "Ainda não há nada salvo nesta conta."; return; }

        string lista = plano.Ligar.Count == 0 ? "Nenhuma otimização nova do Windows."
            : "Estas otimizações serão ligadas (dá para desfazer na aba Otimizar):\n• " + string.Join("\n• ", plano.Ligar.Select(o => o.Titulo));
        if (plano.PrecisamDeAdministrador > 0) lista += $"\n\n{plano.PrecisamDeAdministrador} ficam de fora porque pedem administrador.";
        if (!Dialogo.Perguntar(Window.GetWindow(this)!, "Aplicar o que está salvo?",
                lista + "\n\nOs atalhos, o overlay e o painel deste PC serão trocados pelos salvos.", "Aplicar"))
        {
            _status.Text = "";
            return;
        }

        var falhas = await servico.Aplicar(plano, _app!.Config);
        _app.Config.Salvar();
        _app.RegistrarAtalhos();
        _status.Text = falhas.Count == 0
            ? "Aplicado. Algumas mudanças do Windows só valem depois de sair da conta ou reiniciar."
            : "Aplicado, menos: " + string.Join(", ", falhas) + ".";
    }

    private async Task Sair(ServicoDeConta servico, bool apagar)
    {
        if (apagar && !Dialogo.Perguntar(Window.GetWindow(this)!, "Apagar a conta?",
                "Sua conta e o que foi salvo nela são apagados do servidor. Este PC continua como está.", "Apagar")) return;
        await servico.Sair(apagar);
        _status.Text = apagar ? "Conta apagada." : "Você saiu.";
    }
}

using System.Windows;
using System.Windows.Controls;
using Folga.Core;
using Button = System.Windows.Controls.Button;
using Orientation = System.Windows.Controls.Orientation;

namespace Folga;

public sealed class PaginaRede : System.Windows.Controls.UserControl
{
    private readonly TrocaDeDns _troca = new();
    private readonly TextBlock _atual = Pecas.Texto("Lendo a rede…");
    private readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 0) };
    private readonly StackPanel _lista = new();
    private readonly Button _medir, _voltar;
    private readonly Dictionary<string, string> _tempos = [];
    private App? _app;
    private bool _ocupado;

    public PaginaRede()
    {
        var tudo = new StackPanel { Margin = new Thickness(0, 0, 12, 0) };
        tudo.Children.Add(Pecas.Titulo("Rede"));
        tudo.Children.Add(_atual);
        var explicacao = Pecas.Texto("O DNS é quem traduz o nome de um site no endereço dele. Trocar pode deixar a abertura de páginas mais rápida e bloquear golpes ou anúncios; não muda o ping dentro do jogo. A empresa escolhida passa a saber quais endereços este PC procura. Em rede de trabalho ou escola, ou com VPN, não troque.");
        explicacao.Margin = new Thickness(0, 6, 0, 0);
        tudo.Children.Add(explicacao);

        _medir = Pecas.Botao("Testar qual responde mais rápido", async () => await Medir(), forte: true);
        _voltar = Pecas.Botao("Voltar como era", async () => await Mudar(_troca.Desfazer, "Voltou como era antes do Folga."));
        _voltar.Margin = new Thickness(8, 0, 0, 0);
        var botoes = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 12, 0, 0) };
        botoes.Children.Add(_medir);
        botoes.Children.Add(_voltar);
        if (!Environment.IsPrivilegedProcess)
        {
            var admin = Pecas.Botao("Reabrir como administrador", () => _app?.ReabrirComoAdministrador());
            admin.Margin = new Thickness(8, 0, 0, 0);
            botoes.Children.Add(admin);
        }
        tudo.Children.Add(botoes);
        tudo.Children.Add(_status);
        tudo.Children.Add(Pecas.Secao("Servidores de DNS"));
        tudo.Children.Add(_lista);
        Content = Pecas.Rolagem(tudo);
    }

    public async void Mostrar(App app)
    {
        _app = app;
        await Atualizar();
    }

    internal async Task Atualizar()
    {
        var adaptadores = await Task.Run(_troca.Adaptadores);
        _atual.Text = adaptadores.Count == 0
            ? "Não achei uma conexão com fio ou Wi-Fi ativa."
            : string.Join(" · ", adaptadores.Select(a => $"{a.Nome}: {ProvedoresDeDns.Nomear(a.Atuais)}" + (a.Fixos.Length == 0 ? " (automático)" : "")));
        _voltar.Visibility = _troca.PodeDesfazer && Environment.IsPrivilegedProcess ? Visibility.Visible : Visibility.Collapsed;
        Listar(adaptadores);
    }

    private void Listar(IReadOnlyList<AdaptadorDns> adaptadores)
    {
        _lista.Children.Clear();
        foreach (var provedor in ProvedoresDeDns.Todos)
        {
            bool emUso = adaptadores.Count > 0 && adaptadores.All(a => a.Atuais.Length > 0 && provedor.Ipv4.Contains(a.Atuais[0]));
            var usar = Pecas.Botao(emUso ? "Em uso" : "Usar", async () => await Usar(provedor));
            usar.IsEnabled = !emUso && !_ocupado && Environment.IsPrivilegedProcess && adaptadores.Count > 0;
            string tempo = _tempos.GetValueOrDefault(provedor.Nome, "");
            _lista.Children.Add(Pecas.Linha(provedor.Nome + (tempo.Length > 0 ? $"  ·  {tempo}" : ""),
                                            $"{provedor.Descricao}  {string.Join(" · ", provedor.Ipv4)}", usar));
        }
    }

    private async Task Medir()
    {
        _medir.IsEnabled = false;
        _status.Text = "Perguntando a cada servidor…";
        var medidas = await Task.WhenAll(ProvedoresDeDns.Todos.Select(async p => (p.Nome, Ms: await TrocaDeDns.MedirMs(p.Ipv4[0]))));
        foreach (var (nome, ms) in medidas) _tempos[nome] = ms is { } v ? $"{v:0} ms" : "sem resposta";
        var melhor = medidas.Where(m => m.Ms != null).OrderBy(m => m.Ms).FirstOrDefault();
        _status.Text = melhor.Ms == null
            ? "Nenhum respondeu. A sua rede pode estar bloqueando DNS de fora."
            : $"Agora, daqui, o mais rápido foi {melhor.Nome} ({melhor.Ms:0} ms). Poucos milissegundos de diferença não se percebem.";
        _medir.IsEnabled = true;
        Listar(await Task.Run(_troca.Adaptadores));
    }

    private async Task Usar(ProvedorDns provedor)
    {
        if (_ocupado) return;
        if (!Dialogo.Perguntar(Window.GetWindow(this)!, $"Usar o DNS {provedor.Nome}?",
                $"{provedor.Descricao}\n\nVale para as conexões com fio e Wi-Fi ativas. \"Voltar como era\" desfaz.", "Usar")) return;
        _status.Text = "Testando o servidor…";
        if (await TrocaDeDns.MedirMs(provedor.Ipv4[0]) == null)
        {
            _status.Text = $"{provedor.Nome} não respondeu a partir da sua rede, então não troquei nada.";
            return;
        }
        await Mudar(() => _troca.Aplicar(provedor), $"Agora usando {provedor.Nome}. Se o navegador tiver DNS seguro próprio, ele continua usando o dele.");
    }

    private async Task Mudar(Func<bool> acao, string sucesso)
    {
        if (_ocupado) return;
        _ocupado = true;
        _status.Text = "Mudando…";
        try { _status.Text = await Task.Run(acao) ? sucesso : "O Windows não deixou mudar o DNS."; }
        catch (Exception e) { _status.Text = "Não consegui mudar: " + e.Message; }
        finally { _ocupado = false; }
        await Atualizar();
    }
}

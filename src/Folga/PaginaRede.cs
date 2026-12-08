using System.Windows;
using System.Windows.Controls;
using Folga.Core;
using Button = System.Windows.Controls.Button;
using CheckBox = System.Windows.Controls.CheckBox;
using Orientation = System.Windows.Controls.Orientation;

namespace Folga;

public sealed class PaginaRede : System.Windows.Controls.UserControl
{
    private readonly TrocaDeDns _troca = new();
    private readonly AjustesDaPlaca _placa = new();
    private readonly StackPanel _ajustesDaPlaca = new();
    private readonly TextBlock _atual = Pecas.Texto("Lendo a rede…");
    private readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 0) };
    private readonly StackPanel _lista = new();
    private readonly Button _medir, _voltar;
    private readonly Dictionary<string, string> _tempos = [];
    private readonly TextBlock _velocidade = Pecas.Texto("");
    private readonly System.Windows.Controls.ComboBox _intervalo = new()
    {
        ItemsSource = HistoricoDeRede.Intervalos.Select(i => i.Nome).ToList(), Width = 200,
        HorizontalAlignment = System.Windows.HorizontalAlignment.Left,
    };
    private readonly Button _testar;
    private App? _app;
    private bool _ocupado, _carregando;

    public PaginaRede()
    {
        var tudo = new StackPanel { Margin = new Thickness(0, 0, 12, 0) };
        tudo.Children.Add(Pecas.Titulo("Rede"));
        tudo.Children.Add(Pecas.Secao("Velocidade da internet"));
        tudo.Children.Add(_velocidade);
        _testar = Pecas.Botao("Testar agora", async () => await TestarVelocidade(), forte: true);
        _testar.Margin = new Thickness(0, 0, 16, 0);
        var linha = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0) };
        linha.Children.Add(_testar);
        var rotulo = Pecas.Texto("Testar sozinho:");
        rotulo.VerticalAlignment = VerticalAlignment.Center;
        rotulo.Margin = new Thickness(0, 0, 8, 0);
        linha.Children.Add(rotulo);
        linha.Children.Add(_intervalo);
        linha.Children.Add(new BotaoIa { Foco = "internet", Margin = new Thickness(16, 0, 0, 0) });
        tudo.Children.Add(linha);
        var custo = Pecas.Texto("O último resultado aparece na tecla Rede do Ulanzi Deck. Cada teste baixa e envia dados por uns 16 segundos: numa internet de 500 Mbps, perto de 500 MB só de download. O teste automático não roda com jogo aberto.");
        custo.Margin = new Thickness(0, 6, 0, 0);
        tudo.Children.Add(custo);
        _intervalo.SelectionChanged += (_, _) =>
        {
            if (_carregando || _app == null || _intervalo.SelectedIndex < 0) return;
            _app.Config.IntervaloDoTesteDeRede = HistoricoDeRede.Intervalos[_intervalo.SelectedIndex].Minutos;
            _app.Config.Salvar();
            MostrarVelocidade();
        };

        tudo.Children.Add(Pecas.Secao("Placa de rede (cabo)"));
        var sobrePlaca = Pecas.Texto("Ajustes de economia de energia da placa de rede, pensados para escritório e notebook. Valem só para conexão com fio, não para Wi-Fi. A conexão cai por alguns segundos a cada mudança. O ganho costuma aparecer em engasgos e quedas, e não na média do ping.");
        sobrePlaca.Margin = new Thickness(0, 0, 0, 6);
        tudo.Children.Add(sobrePlaca);
        tudo.Children.Add(_ajustesDaPlaca);

        tudo.Children.Add(Pecas.Secao("DNS"));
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
        _carregando = true;
        _intervalo.SelectedIndex = Math.Max(0, Array.FindIndex(HistoricoDeRede.Intervalos, i => i.Minutos == app.Config.IntervaloDoTesteDeRede));
        _carregando = false;
        MostrarVelocidade();
        await Atualizar();
    }

    private void MostrarVelocidade()
    {
        if (_app == null) return;
        _testar.IsEnabled = !_app.TestandoRede;
        string ultimo = _app.HistoricoDeRede.Ler().LastOrDefault() is { } r
            ? $"Último teste, {HistoricoDeRede.Ha(r.Quando, DateTime.Now)}: download {r.Desce:0} Mbps · upload {r.Sobe:0} Mbps · ping {r.Ping:0} ms"
            : "Nenhum teste guardado ainda.";
        if (_app.Config.IntervaloDoTesteDeRede > 0 && !_app.Config.UsarInternet)
            ultimo += "\nO teste automático está parado: \"Consultar a internet sozinho\" está desmarcado em Ajustes.";
        _velocidade.Text = ultimo;
    }

    private async Task TestarVelocidade()
    {
        if (_app == null) return;
        _testar.IsEnabled = false;
        bool deu = await _app.TestarRedeAsync(texto => _velocidade.Text = texto);
        MostrarVelocidade();
        if (!deu) _velocidade.Text = "Não consegui falar com o servidor de teste.";
    }

    internal async Task Atualizar()
    {
        var adaptadores = await Task.Run(_troca.Adaptadores);
        _atual.Text = adaptadores.Count == 0
            ? "Não achei uma conexão com fio ou Wi-Fi ativa."
            : string.Join(" · ", adaptadores.Select(a => $"{a.Nome}: {ProvedoresDeDns.Nomear(a.Atuais)}" + (a.Fixos.Length == 0 ? " (automático)" : "")));
        _voltar.Visibility = _troca.PodeDesfazer && Environment.IsPrivilegedProcess ? Visibility.Visible : Visibility.Collapsed;
        Listar(adaptadores);
        await MontarPlaca();
    }

    private async Task MontarPlaca()
    {
        var propriedades = await Task.Run(_placa.Ler);
        _ajustesDaPlaca.Children.Clear();
        var presentes = AjustesDaPlaca.Todos.Where(a => _placa.Estado(a, propriedades) != EstadoDoAjuste.Indisponivel).ToList();
        var ausentes = AjustesDaPlaca.Todos.Except(presentes).ToList();
        if (propriedades.Count == 0)
        {
            _ajustesDaPlaca.Children.Add(Pecas.Texto("Não achei uma placa de rede com cabo conectada."));
            return;
        }
        foreach (var ajuste in presentes)
        {
            var chave = new CheckBox
            {
                Style = Pecas.Estilo("Interruptor"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0),
                IsChecked = _placa.Estado(ajuste, propriedades) == EstadoDoAjuste.Aplicado, IsEnabled = Environment.IsPrivilegedProcess && !_ocupado,
            };
            chave.Click += async (_, _) => await AlternarPlaca(ajuste, chave);
            _ajustesDaPlaca.Children.Add(Pecas.Linha(ajuste.Titulo, ajuste.Descricao, new Border(), chave));
        }
        if (ausentes.Count > 0)
        {
            var faltam = Pecas.Texto("Não disponível nesta placa: " + string.Join("; ", ausentes.Select(a => a.Titulo.Replace("Desligar ", "").Replace("Travar ", ""))) +
                                     ". O driver do fabricante da placa costuma oferecer mais opções que o driver genérico do Windows.");
            faltam.Margin = new Thickness(0, 8, 0, 0);
            _ajustesDaPlaca.Children.Add(faltam);
        }
        if (!Environment.IsPrivilegedProcess)
            _ajustesDaPlaca.Children.Add(Pecas.Texto("Para mudar, reabra o Folga como administrador."));
    }

    private async Task AlternarPlaca(AjusteDePlaca ajuste, CheckBox chave)
    {
        if (_ocupado) return;
        bool aplicar = chave.IsChecked == true;
        if (aplicar && ajuste.VelocidadeFixa && !Dialogo.Perguntar(Window.GetWindow(this)!, "Travar a velocidade da placa?",
                $"{ajuste.Descricao}\n\nSe a internet cair depois disso, volte aqui e desligue este ajuste.", "Travar"))
        {
            chave.IsChecked = false;
            return;
        }
        _ocupado = true;
        _status.Text = "Mudando a placa de rede… a conexão cai por alguns segundos.";
        try
        {
            bool mudou = await Task.Run(() => aplicar ? _placa.Aplicar(ajuste) : _placa.Desfazer(ajuste));
            _status.Text = mudou ? $"{ajuste.Titulo}: {(aplicar ? "feito" : "voltou como era")}."
                : aplicar ? "O Windows não deixou mudar a placa de rede." : $"{ajuste.Titulo}: já estava assim antes do Folga, então não mexi.";
        }
        catch (Exception e) { _status.Text = "Não consegui mudar: " + e.Message; }
        finally { _ocupado = false; }
        await MontarPlaca();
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

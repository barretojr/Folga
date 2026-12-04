using System.Windows;
using System.Windows.Controls;
using Folga.Core;

namespace Folga;

public sealed class CartaoCalculadora : System.Windows.Controls.UserControl
{
    private static readonly int[] Memorias = [4, 8, 12, 16, 24, 32, 48, 64, 96, 128];

    private readonly CaixaComBusca _processador = new();
    private readonly CaixaComBusca _placa = new();
    private readonly CaixaComBusca _ram = new();
    private readonly TextBlock _notasProcessador = Pecas.Texto("");
    private readonly TextBlock _notasPlaca = Pecas.Texto("");
    private readonly StackPanel _resultado = new();
    private readonly BotaoIa _ia = new()
    {
        Foco = RelatorioParaIa.FocoPecas, Titulo = "Combinação de peças", Texto = "Pedir à IA a melhor combinação",
        Margin = new Thickness(0, 12, 0, 0),
    };
    private Maquina? _maquina;
    private Peca? _placaDestePc;
    private bool _temSsd = true;

    public CartaoCalculadora()
    {
        var tudo = new StackPanel();
        tudo.Children.Add(new TextBlock { Text = "Onde está o gargalo?", FontSize = 15, FontWeight = FontWeights.SemiBold });
        tudo.Children.Add(Pecas.Texto("Começa com as peças deste PC. Digite para procurar e troque qualquer uma para ver como ficaria."));

        var escolhas = new System.Windows.Controls.Primitives.UniformGrid { Columns = 3, Margin = new Thickness(0, 12, -10, 0) };
        foreach (var (rotulo, caixa, notas) in new[]
                 {
                     ("Processador", _processador, _notasProcessador), ("Placa de vídeo", _placa, _notasPlaca), ("Memória RAM", _ram, (TextBlock?)null),
                 })
        {
            var campo = new StackPanel { Margin = new Thickness(0, 0, 10, 0) };
            campo.Children.Add(new TextBlock { Text = rotulo, Style = Pecas.Estilo("Label"), Margin = new Thickness(0, 0, 0, 4) });
            campo.Children.Add(caixa);
            if (notas != null)
            {
                notas.Margin = new Thickness(0, 5, 0, 0);
                campo.Children.Add(notas);
            }
            escolhas.Children.Add(campo);
            caixa.Escolheu += _ => Calcular();
        }
        tudo.Children.Add(escolhas);
        tudo.Children.Add(_resultado);
        tudo.Children.Add(_ia);
        _ia.Extra = PedidoParaIa;
        Content = new Border { Style = Pecas.Estilo("CardBorder"), Margin = new Thickness(0, 0, 0, 10), Child = tudo };
    }

    public void Preencher(Maquina maquina, string processador, IReadOnlyList<Disco> discos)
    {
        _temSsd = discos.Count == 0 || discos.Any(d => d.Tipo.StartsWith("SSD", StringComparison.Ordinal));
        if (_maquina != null) { Calcular(); return; }
        _maquina = maquina;

        var catalogo = Calculadora.Catalogo;
        var placas = catalogo.Placas.ToList();
        _placaDestePc = Calculadora.AcharPlaca(maquina.Gpu);
        if (_placaDestePc == null && maquina.Gpu.Length > 0)
        {
            _placaDestePc = new Peca(maquina.Gpu, (int)Maquina.Indice(maquina.Gpu, maquina.VramBytes), Gigas(maquina.VramBytes));
            placas.Insert(0, _placaDestePc);
        }

        _processador.Preencher(catalogo.Processadores.Select(p => new ItemDeBusca(p, p.Nome, p.Notas)));
        _placa.Preencher(placas.Select(p => new ItemDeBusca(p, p.Nome, p.Notas)));
        _ram.Preencher(Memorias.Select(gb => new ItemDeBusca(gb, $"{gb} GB")));
        _processador.Escolhido = Calculadora.AcharProcessador(processador);
        _placa.Escolhido = _placaDestePc;
        _ram.Escolhido = Memorias.MinBy(gb => Math.Abs(gb - Gigas(maquina.RamBytes)));
        Calcular();
    }

    private static int Gigas(long bytes) => (int)Math.Round(bytes / 1073741824.0);

    private (string Nome, int Altura, double Peso) ResolucaoDaTela()
    {
        int altura = _maquina == null ? 1080 : Math.Min(_maquina.Largura, _maquina.Altura);
        return Calculadora.Resolucoes.MinBy(r => Math.Abs(r.Altura - altura));
    }

    private string PedidoParaIa()
    {
        if (_processador.Escolhido is not Peca processador || _placa.Escolhido is not Peca placa || _ram.Escolhido is not int ram) return "";
        var tela = ResolucaoDaTela();
        return Calculadora.PedidoParaIa(processador, placa, ram, VramDe(placa), tela.Altura, tela.Peso);
    }

    private int VramDe(Peca placa) => placa == _placaDestePc && _maquina is { VramBytes: > 0 } ? Gigas(_maquina.VramBytes) : placa.Vram;

    private void Calcular()
    {
        if (_maquina == null) return;
        _resultado.Children.Clear();
        _ia.Visibility = Visibility.Collapsed;
        if (_processador.Escolhido is not Peca processador || _placa.Escolhido is not Peca placa || _ram.Escolhido is not int ram)
        {
            _notasProcessador.Text = _notasPlaca.Text = "";
            var falta = Pecas.Texto("Não reconheci uma das peças deste PC. Escolha na lista a mais parecida.");
            falta.Margin = new Thickness(0, 12, 0, 0);
            _resultado.Children.Add(falta);
            return;
        }

        _notasProcessador.Text = $"Índice de jogos {processador.Indice}" + (processador.Notas.Length > 0 ? " · " + processador.Notas : "");
        _notasPlaca.Text = $"Índice de jogos {placa.Indice}" + (placa.Notas.Length > 0 ? " · " + placa.Notas : "");

        foreach (var (nome, altura, peso) in Calculadora.Resolucoes)
        {
            var equilibrio = Calculadora.Comparar(processador.Indice, placa.Indice, peso);
            bool minha = Math.Min(_maquina.Largura, _maquina.Altura) == altura;
            double uso = Calculadora.Aproveitamento(processador.Indice, placa.Indice, peso);
            string detalhe = Calculadora.Descrever(equilibrio) + (uso < 0.95 ? $" A placa rende cerca de {uso:P0} do que poderia." : "");
            Linha(minha ? $"{nome}  ·  sua tela" : nome, detalhe,
                  equilibrio is Equilibrio.ProcessadorSegura or Equilibrio.ProcessadorSeguraMuito ? "Aviso" : "Destaque");
        }

        var tela = ResolucaoDaTela();
        var placasBoas = Calculadora.PlacasParaProcessador(processador, tela.Peso);
        var processadoresBons = Calculadora.ProcessadoresParaPlaca(placa, tela.Peso);
        Linha($"Placas que combinam com o {processador.Nome} em {tela.Nome}",
              placasBoas.Count == 0 ? "Nenhuma da tabela fica equilibrada com este processador nessa resolução." : string.Join(" · ", placasBoas.Select(p => p.Nome)),
              "Destaque");
        Linha($"Processadores que combinam com a {placa.Nome} em {tela.Nome}",
              processadoresBons.Count == 0 ? "Nenhum da tabela fica equilibrado com esta placa nessa resolução." : string.Join(" · ", processadoresBons.Select(p => p.Nome)),
              "Destaque");

        int vram = VramDe(placa);
        Linha("RAM", Calculadora.SobreRam(ram), ram < 12 ? "Aviso" : "Destaque");
        if (vram > 0) Linha("Memória de vídeo", Calculadora.SobreVram(vram), vram < 8 ? "Aviso" : "Destaque");
        if (!_temSsd) Linha("Disco", "Não achei um SSD. Ele não aumenta o FPS, mas acelera muito o carregamento.", "Aviso");

        var catalogo = Calculadora.Catalogo;
        var nota = Pecas.Texto($"Estimativa pela força relativa das peças (tabela de {catalogo.Atualizado}). Não prevê FPS, e cada jogo pesa de um jeito: jogos competitivos cobram mais do processador. {catalogo.Fontes} TFLOPS são de ficha técnica e não servem para comparar fabricantes. Para saber o que acontece no seu jogo, use Medir em Sensores.");
        nota.Margin = new Thickness(0, 12, 0, 0);
        _resultado.Children.Add(nota);

        _ia.Visibility = ((App)System.Windows.Application.Current).Config.IaLigada ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Linha(string titulo, string detalhe, string cor)
    {
        var item = new StackPanel { Margin = new Thickness(0, 12, 0, 0) };
        item.Children.Add(new TextBlock { Text = titulo, FontSize = 13.5, FontWeight = FontWeights.SemiBold, Foreground = Pecas.Cor(cor), TextWrapping = TextWrapping.Wrap });
        item.Children.Add(Pecas.Texto(detalhe));
        _resultado.Children.Add(item);
    }
}

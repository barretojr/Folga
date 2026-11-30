using System.Windows;
using System.Windows.Controls;
using Folga.Core;
using ComboBox = System.Windows.Controls.ComboBox;

namespace Folga;

public sealed class CartaoCalculadora : System.Windows.Controls.UserControl
{
    private static readonly int[] Memorias = [4, 8, 12, 16, 24, 32, 48, 64, 96, 128];

    private readonly ComboBox _processador = new() { MaxDropDownHeight = 320 };
    private readonly ComboBox _placa = new() { MaxDropDownHeight = 320 };
    private readonly ComboBox _ram = new() { MaxDropDownHeight = 320 };
    private readonly StackPanel _resultado = new();
    private Maquina? _maquina;
    private Peca? _placaDestePc;
    private bool _temSsd = true;

    public CartaoCalculadora()
    {
        var tudo = new StackPanel();
        tudo.Children.Add(new TextBlock { Text = "Onde está o gargalo?", FontSize = 15, FontWeight = FontWeights.SemiBold });
        tudo.Children.Add(Pecas.Texto("Começa com as peças deste PC. Troque qualquer uma para ver como ficaria."));

        var escolhas = new System.Windows.Controls.Primitives.UniformGrid { Columns = 3, Margin = new Thickness(0, 12, -10, 0) };
        foreach (var (rotulo, caixa) in new[] { ("Processador", _processador), ("Placa de vídeo", _placa), ("Memória RAM", _ram) })
        {
            var campo = new StackPanel { Margin = new Thickness(0, 0, 10, 0) };
            campo.Children.Add(new TextBlock { Text = rotulo, Style = Pecas.Estilo("Label"), Margin = new Thickness(0, 0, 0, 4) });
            campo.Children.Add(caixa);
            escolhas.Children.Add(campo);
            caixa.SelectionChanged += (_, _) => Calcular();
        }
        tudo.Children.Add(escolhas);
        tudo.Children.Add(_resultado);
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

        _processador.ItemsSource = catalogo.Processadores;
        _placa.ItemsSource = placas;
        _ram.ItemsSource = Memorias.Select(gb => $"{gb} GB").ToList();
        _processador.SelectedItem = Calculadora.AcharProcessador(processador);
        _placa.SelectedItem = _placaDestePc;
        _ram.SelectedIndex = Array.IndexOf(Memorias, Memorias.MinBy(gb => Math.Abs(gb - Gigas(maquina.RamBytes))));
        Calcular();
    }

    private static int Gigas(long bytes) => (int)Math.Round(bytes / 1073741824.0);

    private void Calcular()
    {
        if (_maquina == null) return;
        _resultado.Children.Clear();
        if (_processador.SelectedItem is not Peca processador || _placa.SelectedItem is not Peca placa || _ram.SelectedIndex < 0)
        {
            var falta = Pecas.Texto("Não reconheci uma das peças deste PC. Escolha na lista a mais parecida.");
            falta.Margin = new Thickness(0, 12, 0, 0);
            _resultado.Children.Add(falta);
            return;
        }

        foreach (var (nome, altura, peso) in Calculadora.Resolucoes)
        {
            var equilibrio = Calculadora.Comparar(processador.Indice, placa.Indice, peso);
            bool minha = Math.Min(_maquina.Largura, _maquina.Altura) == altura;
            Linha(minha ? $"{nome}  ·  sua tela" : nome, Calculadora.Descrever(equilibrio),
                  equilibrio is Equilibrio.ProcessadorSegura or Equilibrio.ProcessadorSeguraMuito ? "Aviso" : "Destaque");
        }

        int ram = Memorias[_ram.SelectedIndex];
        int vram = placa == _placaDestePc && _maquina.VramBytes > 0 ? Gigas(_maquina.VramBytes) : placa.Vram;
        Linha("RAM", Calculadora.SobreRam(ram), ram < 12 ? "Aviso" : "Destaque");
        if (vram > 0) Linha("Memória de vídeo", Calculadora.SobreVram(vram), vram < 8 ? "Aviso" : "Destaque");
        if (!_temSsd) Linha("Disco", "Não achei um SSD. Ele não aumenta o FPS, mas acelera muito o carregamento.", "Aviso");

        var nota = Pecas.Texto($"Estimativa pela força relativa das peças (tabela de {Calculadora.Catalogo.Atualizado}). Não prevê FPS, e cada jogo pesa de um jeito: jogos competitivos cobram mais do processador. Para saber o que acontece no seu jogo, use Medir em Sensores.");
        nota.Margin = new Thickness(0, 12, 0, 0);
        _resultado.Children.Add(nota);
    }

    private void Linha(string titulo, string detalhe, string cor)
    {
        var item = new StackPanel { Margin = new Thickness(0, 12, 0, 0) };
        item.Children.Add(new TextBlock { Text = titulo, FontSize = 13.5, FontWeight = FontWeights.SemiBold, Foreground = Pecas.Cor(cor), TextWrapping = TextWrapping.Wrap });
        item.Children.Add(Pecas.Texto(detalhe));
        _resultado.Children.Add(item);
    }
}

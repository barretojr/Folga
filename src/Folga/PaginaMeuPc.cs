// Meu PC: um cartão por parte do computador, e um botão que copia tudo para mandar a quem vai ajudar.
using System.Windows;
using System.Windows.Controls;
using Folga.Core;
using Orientation = System.Windows.Controls.Orientation;

namespace Folga;

public sealed class PaginaMeuPc : System.Windows.Controls.UserControl
{
    private readonly StackPanel _cartoes = new();
    private readonly CartaoCalculadora _calculadora = new();
    private readonly TextBlock _status = Pecas.Texto("Lendo o computador…");
    private readonly System.Windows.Controls.Button _copiar;
    private string _texto = "";
    private bool _lendo;

    public PaginaMeuPc()
    {
        _copiar = Pecas.Botao("Copiar tudo", () =>
        {
            try { System.Windows.Clipboard.SetText(_texto); _status.Text = "Copiado. Cole onde quiser."; }
            catch (System.Runtime.InteropServices.ExternalException) { _status.Text = "A área de transferência está ocupada. Tente de novo."; }
        });
        var cabeca = new DockPanel { Margin = new Thickness(0, 0, 0, 14) };
        DockPanel.SetDock(_copiar, Dock.Right);
        cabeca.Children.Add(_copiar);
        var titulos = new StackPanel();
        titulos.Children.Add(Pecas.Titulo("Meu PC"));
        titulos.Children.Add(_status);
        cabeca.Children.Add(titulos);

        var tudo = new StackPanel { Margin = new Thickness(0, 0, 12, 0) };
        tudo.Children.Add(cabeca);
        tudo.Children.Add(_calculadora);
        tudo.Children.Add(_cartoes);
        Content = Pecas.Rolagem(tudo);
    }

    public async void Mostrar() => await Carregar();

    internal async Task Carregar()
    {
        if (_lendo) return;
        _lendo = true;
        _copiar.IsEnabled = false;
        try
        {
            var (partes, maquina, processador, instalados) = await Task.Run(Ler);
            _calculadora.Preencher(maquina, processador, instalados);
            _cartoes.Children.Clear();
            foreach (var (titulo, linhas) in partes)
            {
                var cartao = new StackPanel();
                cartao.Children.Add(new TextBlock { Text = titulo, Style = Pecas.Estilo("Label") });
                foreach (var (principal, detalhe) in linhas)
                {
                    cartao.Children.Add(new TextBlock { Text = principal, FontSize = 14, TextWrapping = TextWrapping.Wrap });
                    var d = Pecas.Texto(detalhe);
                    d.Margin = new Thickness(0, 2, 0, 8);
                    if (detalhe.Length > 0) cartao.Children.Add(d);
                }
                _cartoes.Children.Add(new Border { Style = Pecas.Estilo("CardBorder"), Margin = new Thickness(0, 0, 0, 10), Child = cartao });
            }
            _texto = string.Join(Environment.NewLine, partes.SelectMany(p => new[] { p.Titulo }
                .Concat(p.Linhas.Select(l => "  " + l.Principal + (l.Detalhe.Length > 0 ? " · " + l.Detalhe : "")))));
            _status.Text = "O que este computador tem. É o que o Folga usa para recomendar as opções dos jogos.";
            _copiar.IsEnabled = true;
        }
        catch (Exception e) { _status.Text = "Não consegui ler o computador: " + e.Message; }
        finally { _lendo = false; }
    }

    private static (List<(string Titulo, List<(string Principal, string Detalhe)> Linhas)> Partes, Maquina Maquina, string Processador, List<Disco> Discos) Ler()
    {
        var maquina = Maquina.Ler();
        var driver = Driver.Ler(maquina.Gpu);
        var pentes = MeuPc.Pentes();
        var memoria = Memoria.Ler();
        var volumes = System.IO.DriveInfo.GetDrives().Where(d => d.DriveType == System.IO.DriveType.Fixed && d.IsReady)
            .Select(d => $"{d.Name.TrimEnd('\\')} {Formato.Bytes(d.TotalFreeSpace)} livres de {Formato.Bytes(d.TotalSize)}");

        var instalados = MeuPc.Discos();
        var processador = MeuPc.Processador();
        var discos = instalados.Select(d => (d.Nome, $"{d.Tipo} · {Formato.Bytes(d.Bytes)}")).ToList();
        discos.Add(("Espaço livre", string.Join(" · ", volumes)));

        var ram = new List<(string, string)>
        {
            ($"{Formato.Bytes(memoria.Total)} utilizáveis", pentes.Count == 0 ? "" : $"{pentes.Count} pente(s) instalado(s)"),
        };
        ram.AddRange(pentes.Select(p => ($"{p.Fabricante} {p.Modelo}".Trim(),
                                         $"{Formato.Bytes(p.Bytes)} · {p.Mhz} MT/s{(p.MhzMaximo > p.Mhz ? $" (aguenta {p.MhzMaximo})" : "")} · {p.Posicao}")));

        List<(string, List<(string, string)>)> partes =
        [
            ("Sistema", [(MeuPc.Windows(), ""), (MeuPc.PlacaMae(), "Placa-mãe")]),
            ("Processador", [(processador, $"{Environment.ProcessorCount} threads")]),
            ("Placa de vídeo", [(maquina.Gpu.Length > 0 ? maquina.Gpu : "Não identificada",
                (maquina.VramBytes > 0 ? $"{Formato.Bytes(maquina.VramBytes)} de memória de vídeo" : "") +
                (driver == null ? "" : $" · driver {driver.Versao}" + (driver.Data is { } d ? $" de {d:dd/MM/yyyy}" : "")))]),
            ("Memória", ram),
            ("Armazenamento", discos),
            ("Monitores", MeuPc.Monitores().Select(t => (t.Nome + (t.Principal ? " (principal)" : ""),
                $"{t.Largura}×{t.Altura} a {t.Hertz} Hz" + (t.HertzMaximo > t.Hertz + 1 ? $" · aceita {t.HertzMaximo} Hz" : ""))).ToList()),
        ];
        return (partes, maquina, processador, instalados);
    }
}

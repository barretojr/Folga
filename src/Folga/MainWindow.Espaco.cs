// O mapa de unidades segue a ideia do DriveMap.cs do ResetExplode (MIT, © Gustavo).
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Folga.Core;

namespace Folga;

public sealed record LinhaEspaco(string Icone, string Nome, string Caminho, string Tamanho, double Fracao, NoPasta? No);

public partial class MainWindow
{
    private const string IconePasta = "", IconeArquivo = "";
    private Analise? _analise;
    private NoPasta? _atual;
    private CancellationTokenSource? _ctsEspaco;

    private void MostrarUnidades()
    {
        PainelUnidades.Children.Clear();
        foreach (var d in DriveInfo.GetDrives())
        {
            try
            {
                if (!d.IsReady || d.DriveType is not (DriveType.Fixed or DriveType.Removable)) continue;
                var barra = new System.Windows.Controls.ProgressBar
                {
                    Style = (Style)FindResource("Barra"), Margin = new Thickness(0, 7, 0, 5),
                    Value = 1.0 - (double)d.TotalFreeSpace / d.TotalSize,
                };
                var corpo = new StackPanel { Width = 190 };
                corpo.Children.Add(new TextBlock { Text = $"{d.Name.TrimEnd('\\')}  {d.VolumeLabel}".Trim(), FontSize = 13 });
                corpo.Children.Add(barra);
                corpo.Children.Add(new TextBlock
                {
                    Text = $"{Formato.Bytes(d.TotalFreeSpace)} livres de {Formato.Bytes(d.TotalSize)}",
                    FontSize = 11, FontWeight = FontWeights.Normal,
                });
                var botao = new System.Windows.Controls.Button
                {
                    Style = (Style)FindResource("Botao"), Content = corpo, Margin = new Thickness(0, 0, 10, 0), Tag = d.Name,
                };
                botao.Click += async (s, _) => await MedirAsync((string)((FrameworkElement)s).Tag);
                PainelUnidades.Children.Add(botao);
            }
            catch (IOException) { /* unidade saiu no meio da leitura */ }
        }
    }

    private async void EscolherPasta_Click(object sender, RoutedEventArgs e)
    {
        var d = new Microsoft.Win32.OpenFolderDialog();
        if (d.ShowDialog(this) == true) await MedirAsync(d.FolderName);
    }

    private void CancelarEspaco_Click(object sender, RoutedEventArgs e) => _ctsEspaco?.Cancel();

    private async Task MedirAsync(string pasta)
    {
        _ctsEspaco?.Cancel();
        var cts = _ctsEspaco = new CancellationTokenSource();
        BtnCancelarEspaco.Visibility = Visibility.Visible;
        (_analise, _atual) = (null, null);
        ListaEspaco.ItemsSource = null;
        BtnSubir.IsEnabled = false;
        EspacoStatus.Text = $"Medindo {pasta}…";
        var andamento = new Progress<long>(b =>
        {
            if (cts == _ctsEspaco && _analise == null) EspacoStatus.Text = $"Medindo {pasta}… {Formato.Bytes(b)}";
        });
        try
        {
            var analise = await Task.Run(() => Espaco.Analisar(pasta, cts.Token, andamento), cts.Token);
            if (cts != _ctsEspaco) return;
            _analise = analise;
            await EntrarAsync(analise.Raiz);
        }
        catch (OperationCanceledException) { if (cts == _ctsEspaco) EspacoStatus.Text = "Medição cancelada."; }
        catch (Exception ex) { if (cts == _ctsEspaco) EspacoStatus.Text = "Não consegui medir: " + ex.Message; }
        finally
        {
            if (cts == _ctsEspaco) { BtnCancelarEspaco.Visibility = Visibility.Collapsed; _ctsEspaco = null; }
            cts.Dispose();
        }
    }

    private async Task EntrarAsync(NoPasta no)
    {
        _atual = no;
        SoMaiores.IsChecked = false;
        string caminho = no.Caminho;
        var arquivos = await Task.Run(() => Espaco.ArquivosDe(caminho));
        if (_atual != no) return;

        long total = Math.Max(1, no.Tamanho);
        ListaEspaco.ItemsSource = no.Pastas
            .Select(p => (p.Tamanho, Linha: new LinhaEspaco(IconePasta, p.Nome, p.Caminho,
                                                              Formato.Bytes(p.Tamanho), (double)p.Tamanho / total, p)))
            .Concat(arquivos.Select(a => (a.Tamanho, Linha: DeArquivo(a, Path.GetFileName(a.Caminho), total))))
            .OrderByDescending(x => x.Tamanho).Take(500).Select(x => x.Linha).ToList();

        EspacoStatus.Text = $"{caminho}  ·  {Formato.Bytes(no.Tamanho)}  ·  {no.Arquivos:N0} arquivos" +
                            (_analise?.Ilegiveis > 0 ? $"  ·  {_analise.Ilegiveis} pastas sem permissão ficaram de fora" : "");
        BtnSubir.IsEnabled = no.Pai != null;
    }

    private static LinhaEspaco DeArquivo(ArquivoGrande a, string nome, long total) =>
        new(IconeArquivo, nome, a.Caminho, Formato.Bytes(a.Tamanho), (double)a.Tamanho / total, null);

    private async void Subir_Click(object sender, RoutedEventArgs e)
    {
        if (_atual?.Pai is { } pai) await EntrarAsync(pai);
    }

    private async void SoMaiores_Click(object sender, RoutedEventArgs e)
    {
        if (_analise == null) { SoMaiores.IsChecked = false; return; }
        if (SoMaiores.IsChecked == true)
        {
            long total = Math.Max(1, _analise.Maiores.FirstOrDefault()?.Tamanho ?? 1);
            ListaEspaco.ItemsSource = _analise.Maiores.Select(a => DeArquivo(a, a.Caminho, total)).ToList();
            BtnSubir.IsEnabled = false;
        }
        else if (_atual != null) await EntrarAsync(_atual);
    }

    private async void ListaEspaco_DuploClique(object sender, MouseButtonEventArgs e)
    {
        if ((e.OriginalSource as FrameworkElement)?.DataContext is LinhaEspaco { No: { } no }) await EntrarAsync(no);
    }

    private void AbrirNoExplorer_Click(object sender, RoutedEventArgs e)
    {
        if (ItemDe<LinhaEspaco>(sender) is { } l) AbrirNoExplorer(l.Caminho);
    }
}

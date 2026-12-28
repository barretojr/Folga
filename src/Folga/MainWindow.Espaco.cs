using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Folga.Core;

namespace Folga;

public sealed record LinhaEspaco(string Icone, string Nome, string Caminho, string Tamanho, double Fracao, NoPasta? No)
{
    public ProgramaInstalado? Programa { get; init; }
    public bool PodeApagar { get; init; }
    public Visibility VerApagar => PodeApagar ? Visibility.Visible : Visibility.Hidden;
    public Visibility VerDesinstalar => Programa == null ? Visibility.Hidden : Visibility.Visible;
    public string Dica => Programa == null ? Caminho : $"{Caminho}\nPrograma instalado: {Programa.Nome}";
}

public partial class MainWindow
{
    private const string IconePasta = "", IconeArquivo = "";
    private Analise? _analise;
    private NoPasta? _atual;
    private CancellationTokenSource? _ctsEspaco;
    private List<ProgramaInstalado> _programas = [];
    private readonly Dictionary<string, (Analise Analise, DateTime Quando)> _medidas = new(StringComparer.OrdinalIgnoreCase);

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
                botao.Click += async (s, _) => await AbrirUnidadeAsync((string)((FrameworkElement)s).Tag);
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

    /// <summary>Disco já medido volta na hora; clicar nele de novo mede outra vez.</summary>
    private async Task AbrirUnidadeAsync(string unidade)
    {
        if (!_medidas.TryGetValue(unidade, out var m) || m.Analise == _analise) { await MedirAsync(unidade); return; }
        _ctsEspaco?.Cancel();
        _analise = m.Analise;
        await EntrarAsync(m.Analise.Raiz);
        EspacoStatus.Text += $"  ·  medido às {m.Quando:HH:mm}, clique no disco para medir de novo";
    }

    private void CancelarEspaco_Click(object sender, RoutedEventArgs e) => _ctsEspaco?.Cancel();

    private async Task MedirAsync(string pasta)
    {
        _ctsEspaco?.Cancel();
        var cts = _ctsEspaco = new CancellationTokenSource();
        BtnCancelarEspaco.Visibility = Visibility.Visible;
        (_analise, _atual) = (null, null);
        ListaEspaco.ItemsSource = null;
        BtnSubir.Visibility = Visibility.Collapsed;
        MostrarTrilha(null);
        EspacoStatus.Text = $"Medindo {pasta}…";
        var andamento = new Progress<long>(b =>
        {
            if (cts == _ctsEspaco && _analise == null) EspacoStatus.Text = $"Medindo {pasta}… {Formato.Bytes(b)}";
        });
        try
        {
            _programas = await Task.Run(Programas.Listar);
            var analise = await Task.Run(() => Espaco.Analisar(pasta, cts.Token, andamento), cts.Token);
            if (cts != _ctsEspaco) return;
            _analise = analise;
            _medidas[pasta] = (analise, DateTime.Now);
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
            .OrderByDescending(x => x.Tamanho).Take(500).Select(x => ComPrograma(x.Linha)).ToList();
        MostrarTrilha(no);

        EspacoStatus.Text = $"{caminho}  ·  {Formato.Bytes(no.Tamanho)}  ·  {no.Arquivos:N0} arquivos" +
                            NaoMedido(no) + (_analise?.Ilegiveis > 0 ? $"  ·  {_analise.Ilegiveis} pastas sem permissão ficaram de fora" : "");
        BtnSubir.Visibility = no.Pai != null ? Visibility.Visible : Visibility.Collapsed;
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
            MostrarMaiores();
        }
        else if (_atual != null) await EntrarAsync(_atual);
    }

    private void MostrarMaiores()
    {
        long total = Math.Max(1, _analise!.Maiores.FirstOrDefault()?.Tamanho ?? 1);
        ListaEspaco.ItemsSource = _analise.Maiores.Select(a => ComPrograma(DeArquivo(a, a.Caminho, total))).ToList();
        MostrarTrilha(null);
        BtnSubir.Visibility = Visibility.Collapsed;
    }

    private async void ListaEspaco_DuploClique(object sender, MouseButtonEventArgs e)
    {
        // Dois cliques rápidos num botão ou na caixa não entram na pasta.
        for (var v = e.OriginalSource as DependencyObject; v is System.Windows.Media.Visual; v = System.Windows.Media.VisualTreeHelper.GetParent(v))
            if (v is System.Windows.Controls.Primitives.ButtonBase) return;
        if ((e.OriginalSource as FrameworkElement)?.DataContext is LinhaEspaco { No: { } no }) await EntrarAsync(no);
    }

    private void AbrirNoExplorer_Click(object sender, RoutedEventArgs e)
    {
        if (ItemDe<LinhaEspaco>(sender) is { } l) AbrirNoExplorer(l.Caminho);
    }

    private static readonly Pastas PastasDoUsuario = Pastas.Atuais();

    private static bool DoSistema(string caminho) =>
        ProtecaoDaTela.Protegido(caminho, PastasDoUsuario, AppContext.BaseDirectory, Config.Pasta);

    private LinhaEspaco ComPrograma(LinhaEspaco l) => l with
    {
        Programa = Programas.Dono(l.Caminho, _programas, PastasDoUsuario),
        // Em Program Files quem tira é o desinstalador.
        PodeApagar = !DoSistema(l.Caminho) && !ProtecaoDaTela.EmProgramFiles(l.Caminho),
    };

    private static bool PodeEsvaziar(string pasta) =>
        !ProtecaoDaTela.EmProgramFiles(pasta) &&
        (!DoSistema(pasta) || pasta.Equals(PastasDoUsuario.Downloads, StringComparison.OrdinalIgnoreCase));

    /// <summary>Só na raiz do disco: o que o Windows diz estar usado e a medição não alcançou.</summary>
    private static string NaoMedido(NoPasta no)
    {
        if (no.Pai != null || Path.GetPathRoot(no.Nome) != no.Nome) return "";
        try
        {
            var d = new DriveInfo(no.Nome);
            long fora = d.TotalSize - d.TotalFreeSpace - no.Tamanho;
            return fora > 1L << 30 ? $"  ·  {Formato.Bytes(fora)} do sistema não medidos" : "";
        }
        catch (Exception e) when (e is IOException or ArgumentException) { return ""; }
    }

    private void MostrarTrilha(NoPasta? no)
    {
        TrilhaEspaco.Children.Clear();
        BtnEsvaziar.Visibility = no != null && PodeEsvaziar(no.Caminho) ? Visibility.Visible : Visibility.Collapsed;
        BtnProgramas.Visibility = no != null && ProtecaoDaTela.EmProgramFiles(no.Caminho) ? Visibility.Visible : Visibility.Collapsed;
        for (var n = no; n != null; n = n.Pai)
        {
            var alvo = n;
            var botao = new System.Windows.Controls.Button { Style = (Style)FindResource("Link"), Content = n.Nome, VerticalAlignment = VerticalAlignment.Center };
            botao.Click += async (_, _) => await EntrarAsync(alvo);
            TrilhaEspaco.Children.Insert(0, botao);
            if (n.Pai != null) TrilhaEspaco.Children.Insert(0, new TextBlock { Text = "  ›  ", VerticalAlignment = VerticalAlignment.Center });
        }
    }

    private static void AbrirProgramas()
    {
        string control = Path.Combine(Environment.SystemDirectory, "control.exe");
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(control, "appwiz.cpl") { UseShellExecute = false })?.Dispose();
    }

    private void Programas_Click(object sender, RoutedEventArgs e) => AbrirProgramas();

    private void Desinstalar_Click(object sender, RoutedEventArgs e)
    {
        if (ItemDe<LinhaEspaco>(sender) is { Programa: { } p }) Desinstalar(p);
    }

    private void Desinstalar(ProgramaInstalado p)
    {
        // Registro só do usuário pode ser escrito por qualquer programa: nesse caso quem desinstala é o Windows.
        var comando = p.DaMaquina ? Programas.Comando(p.Desinstalar, Environment.SystemDirectory) : null;
        if (comando is { } c && File.Exists(c.Programa))
        {
            if (!Confirmar($"Desinstalar {p.Nome}?", "Abre o desinstalador do próprio programa. Depois, meça de novo.", "Desinstalar")) return;
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(c.Programa, c.Argumentos) { UseShellExecute = true })?.Dispose();
                return;
            }
            catch (System.ComponentModel.Win32Exception ex) { EspacoStatus.Text = "Não consegui abrir o desinstalador: " + ex.Message; }
        }
        else if (!Confirmar($"Desinstalar {p.Nome}?", $"Abre a lista de programas do Windows. Procure por “{p.Nome}”.", "Abrir a lista")) return;
        AbrirProgramas();
    }

    private void ApagarEspaco_Click(object sender, RoutedEventArgs e)
    {
        if (ItemDe<LinhaEspaco>(sender) is { } l) ApagarItens([l], l.Nome, l.Tamanho);
    }

    private void ApagarSelecionados_Click(object sender, RoutedEventArgs e)
    {
        var sel = ListaEspaco.SelectedItems.Cast<LinhaEspaco>().ToList();
        if (sel.Count == 0) { EspacoStatus.Text = "Marque as caixas dos itens que quer apagar."; return; }
        ApagarItens(sel, sel.Count == 1 ? sel[0].Nome : $"{sel.Count} itens", sel.Count == 1 ? sel[0].Tamanho : "");
    }

    private void EsvaziarPasta_Click(object sender, RoutedEventArgs e)
    {
        // Downloads não se apaga, mas pode ser esvaziada.
        if (_atual == null || !PodeEsvaziar(_atual.Caminho)) { EspacoStatus.Text = "Entre numa pasta (não a raiz do disco nem do sistema) para esvaziar."; return; }
        // lê do disco, não da lista: ela mostra só os 500 maiores
        List<LinhaEspaco> itens;
        try
        {
            itens = new DirectoryInfo(_atual.Caminho).EnumerateFileSystemInfos()
                .Where(f => (f.Attributes & FileAttributes.ReparsePoint) == 0)
                .Select(f => new LinhaEspaco("", f.Name, f.FullName, "", 0, f is DirectoryInfo ? _atual : null)).ToList();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { EspacoStatus.Text = "Não consegui ler a pasta: " + ex.Message; return; }
        if (itens.Count == 0) { EspacoStatus.Text = "A pasta já está vazia."; return; }
        ApagarItens(itens, "tudo dentro de " + Path.GetFileName(_atual.Caminho.TrimEnd('\\')), Formato.Bytes(_atual.Tamanho), esvaziar: true);
    }

    private async void ApagarItens(List<LinhaEspaco> itens, string o_que, string tamanho, bool esvaziar = false)
    {
        var alvos = itens.Where(i => !DoSistema(i.Caminho)).ToList();
        if (alvos.Count == 0) { EspacoStatus.Text = "Isso é do sistema ou uma pasta sua principal: o Folga não apaga."; return; }
        // Pasta de programa instalado se desinstala; apagar na mão deixa o Windows achando que ele existe.
        if (alvos.Count == 1 && Programas.Dono(alvos[0].Caminho, _programas, PastasDoUsuario) is { } dono &&
            dono.Pasta.Equals(Pastas.Normalizar(alvos[0].Caminho), StringComparison.OrdinalIgnoreCase)) { Desinstalar(dono); return; }
        if (alvos.Any(a => ProtecaoDaTela.EmProgramFiles(a.Caminho)))
        {
            if (Confirmar("É de um programa instalado", "Apagar arquivos em Program Files quebra o programa. Desinstale pela lista do Windows.", "Abrir a lista")) AbrirProgramas();
            return;
        }
        string lista = string.Join("\n", alvos.Take(8).Select(i => "• " + i.Caminho)) + (alvos.Count > 8 ? $"\n• e mais {alvos.Count - 8}" : "");
        if (!Confirmar($"Apagar {o_que}?",
                       $"{lista}\n\n{tamanho}\nVai para a Lixeira. Se for grande demais para ela, o Windows pergunta se apaga de vez.", "Apagar")) return;

        const Microsoft.VisualBasic.FileIO.UIOption ui = Microsoft.VisualBasic.FileIO.UIOption.AllDialogs;
        const Microsoft.VisualBasic.FileIO.RecycleOption lixeira = Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin;
        var feitos = new List<LinhaEspaco>();
        string? erro = null;
        foreach (var i in alvos)
        {
            try
            {
                if (i.No != null || Directory.Exists(i.Caminho)) Microsoft.VisualBasic.FileIO.FileSystem.DeleteDirectory(i.Caminho, ui, lixeira);
                else Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(i.Caminho, ui, lixeira);
                feitos.Add(i);
            }
            catch (OperationCanceledException) { break; }
            catch (Exception ex) { erro = $"{i.Nome}: {ex.Message}"; }
        }
        string aviso = (feitos.Count > 0 ? $"Apagado: {feitos.Count} item(ns). O espaço do disco volta quando a Lixeira for esvaziada." : "Nada foi apagado.") +
                       (erro != null ? "  Falhou: " + erro : "");
        if (_analise is { } analise)
        {
            ListaEspaco.IsEnabled = false;
            await Task.Run(() => Espaco.Atualizar(analise, alvos.Select(a => a.Caminho)));
            ListaEspaco.IsEnabled = true;
            // Outra medição guardada pode conter o que saiu.
            foreach (var chave in _medidas.Where(m => m.Value.Analise != analise).Select(m => m.Key).ToList()) _medidas.Remove(chave);
            if (analise != _analise) return;
            if (SoMaiores.IsChecked == true) MostrarMaiores();
            else if (_atual != null) await EntrarAsync(_atual);
        }
        MostrarUnidades();
        EspacoStatus.Text = aviso;
    }
}

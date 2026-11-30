using System.Windows;
using Folga.Core;

namespace Folga;

public sealed class LinhaRegra(Achado achado, Action mudou) : Notifica
{
    private bool _marcada = achado.Regra.MarcadaPorPadrao && achado.Abertos.Length == 0;

    public Achado Achado { get; } = achado;
    public bool Marcada { get => _marcada; set { if (Mudar(ref _marcada, value)) mudou(); } }
    public bool PodeMarcar => Achado.Abertos.Length == 0;
    public string Titulo => $"{Achado.Regra.Nome}  ·  {Categoria}";
    public string Impacto => Achado.Regra.Impacto;
    public string Tamanho => Formato.Bytes(Achado.Bytes);
    public string Quantos => Achado.Arquivos.Count == 1 ? "1 arquivo" : $"{Achado.Arquivos.Count:N0} arquivos";
    public string Aviso => Achado.Abertos.Length > 0
        ? $"Feche antes e analise de novo: {string.Join(", ", Achado.Abertos)}"
        : Achado.Regra.Risco == Risco.Seguro ? "" : "Marque só se não se importar de baixar ou gerar de novo.";
    public Visibility AvisoVisivel => Aviso.Length > 0 ? Visibility.Visible : Visibility.Collapsed;

    private string Categoria => Achado.Regra.Categoria switch
    {
        "system" => "Sistema",
        "browser" => "Navegador",
        "application" => "Aplicativo",
        "development" => "Desenvolvimento",
        "ai" => "IA",
        "container" => "Contêiner",
        var c => c,
    };
}

public partial class MainWindow
{
    private readonly Limpador _limpador = new(Pastas.Atuais());
    private List<LinhaRegra> _regras = [];
    private CancellationTokenSource? _ctsLimpeza;

    private async void Analisar_Click(object sender, RoutedEventArgs e) => await AnalisarAsync();

    private void CancelarLimpeza_Click(object sender, RoutedEventArgs e) => _ctsLimpeza?.Cancel();

    private void Ocupado(bool sim)
    {
        BtnAnalisar.IsEnabled = !sim;
        ListaRegras.IsEnabled = !sim;
        BtnCancelarLimpeza.Visibility = sim ? Visibility.Visible : Visibility.Collapsed;
        if (sim) BtnLimpar.IsEnabled = false;
    }

    private async Task AnalisarAsync()
    {
        using var cts = _ctsLimpeza = new CancellationTokenSource();
        Ocupado(true);
        ListaRegras.ItemsSource = null;
        _regras = [];
        var andamento = new Progress<string>(nome => LimpezaStatus.Text = "Analisando: " + nome);
        try
        {
            var (achados, recusadas) = await Task.Run(() =>
            {
                var catalogo = LeitorDeRegras.Embutidas();
                var lista = new List<Achado>();
                var regras = Environment.IsPrivilegedProcess
                    ? [.. catalogo.Regras, .. RegrasDoSistema.Todas()]
                    : catalogo.Regras;
                foreach (var regra in regras)
                {
                    cts.Token.ThrowIfCancellationRequested();
                    ((IProgress<string>)andamento).Report(regra.Nome);
                    var a = _limpador.Analisar(regra, cts.Token);
                    if (a.Arquivos.Count > 0) lista.Add(a);
                }
                return (lista, catalogo.Recusadas.Count);
            }, cts.Token);

            _regras = achados.OrderByDescending(a => a.Bytes).Select(a => new LinhaRegra(a, AtualizarTotal)).ToList();
            ListaRegras.ItemsSource = _regras;
            AtualizarTotal();
            if (recusadas > 0) LimpezaStatus.Text += $" {recusadas} regra(s) recusada(s) na leitura.";
        }
        catch (OperationCanceledException) { LimpezaStatus.Text = "Análise cancelada."; }
        catch (Exception ex) { LimpezaStatus.Text = "A análise falhou: " + ex.Message; }
        finally { Ocupado(false); BtnLimpar.IsEnabled = _regras.Any(r => r.Marcada); _ctsLimpeza = null; }
    }

    /// <summary>Soma sem contar duas vezes um arquivo que duas regras pegam.</summary>
    private static long Somar(IEnumerable<LinhaRegra> linhas) =>
        linhas.SelectMany(l => l.Achado.Arquivos).DistinctBy(a => a.Caminho, StringComparer.OrdinalIgnoreCase).Sum(a => a.Tamanho);

    private void AtualizarTotal()
    {
        var marcadas = _regras.Where(r => r.Marcada).ToList();
        LimpezaStatus.Text = _regras.Count == 0
            ? "Nada para limpar."
            : $"Encontrados {Formato.Bytes(Somar(_regras))}. Marcados: {Formato.Bytes(Somar(marcadas))}.";
        BtnLimpar.IsEnabled = marcadas.Count > 0;
    }

    private async void Limpar_Click(object sender, RoutedEventArgs e)
    {
        var marcadas = _regras.Where(r => r.Marcada).ToList();
        if (marcadas.Count == 0) return;
        string lista = string.Join("\n", marcadas.Take(12).Select(r => $"• {r.Achado.Regra.Nome} ({r.Tamanho})"));
        if (marcadas.Count > 12) lista += $"\n• e mais {marcadas.Count - 12}";
        if (!Confirmar($"Apagar {Formato.Bytes(Somar(marcadas))}?",
                       $"{lista}\n\nOs arquivos são apagados de vez, sem passar pela Lixeira.", "Apagar")) return;

        using var cts = _ctsLimpeza = new CancellationTokenSource();
        Ocupado(true);
        var andamento = new Progress<string>(nome => LimpezaStatus.Text = "Limpando: " + nome);
        var feitos = new List<Limpado>();
        string? erro = null;
        try
        {
            await Task.Run(() =>
            {
                foreach (var linha in marcadas)
                {
                    if (cts.Token.IsCancellationRequested) break;
                    ((IProgress<string>)andamento).Report(linha.Achado.Regra.Nome);
                    var r = _limpador.Limpar(linha.Achado, cts.Token);
                    feitos.Add(r);
                    Historico.Anotar(r);
                }
            });
        }
        catch (Exception ex) { erro = ex.Message; }
        _ctsLimpeza = null;
        if (!IsLoaded) return; // a janela foi fechada no meio: o que foi feito está no histórico

        string resumo = $"Liberados {Formato.Bytes(feitos.Sum(f => f.Bytes))} em {feitos.Sum(f => f.Apagados):N0} arquivos.";
        int falhas = feitos.Sum(f => f.Falhas), mantidos = feitos.Sum(f => f.Mantidos);
        int bloqueadas = feitos.Count(f => f.Status == StatusLimpeza.Bloqueado);
        if (falhas > 0) resumo += $" {falhas:N0} em uso ou sem permissão.";
        if (mantidos > 0) resumo += $" {mantidos:N0} mantidos porque mudaram desde a análise.";
        if (bloqueadas > 0) resumo += $" {bloqueadas} item(ns) pulados porque o app abriu.";
        if (cts.IsCancellationRequested) resumo += " Cancelado no meio.";
        if (erro != null) resumo += " Parou com erro: " + erro;

        await AnalisarAsync();
        LimpezaStatus.Text = resumo;
        MostrarHistorico();
    }

    /// <summary>Windows Update, Windows antigo e afins ficam com o limpador do próprio Windows.</summary>
    private void LimpezaDoWindows_Click(object sender, RoutedEventArgs e)
    {
        string cleanmgr = Path.Combine(Environment.SystemDirectory, "cleanmgr.exe");
        try
        {
            var inicio = File.Exists(cleanmgr)
                ? new System.Diagnostics.ProcessStartInfo(cleanmgr) { UseShellExecute = true }
                : new System.Diagnostics.ProcessStartInfo("ms-settings:storagesense") { UseShellExecute = true };
            System.Diagnostics.Process.Start(inicio)?.Dispose();
        }
        catch (System.ComponentModel.Win32Exception ex) { LimpezaStatus.Text = ex.Message; }
    }

    private void VerPastaRegra_Click(object sender, RoutedEventArgs e)
    {
        if (ItemDe<LinhaRegra>(sender) is { Achado.Arquivos: [var primeiro, ..] } && Directory.Exists(primeiro.Raiz))
            AbrirNoExplorer(primeiro.Raiz);
    }

    private void MostrarHistorico()
    {
        try
        {
            var h = Historico.Ler(200).Where(r => r.Apagados > 0).Take(3).ToList();
            HistoricoTexto.Text = h.Count == 0
                ? "Nenhuma ainda."
                : string.Join("\n", h.Select(r => $"{r.Quando:dd/MM HH:mm}  ·  {r.Nome}  ·  {Formato.Bytes(r.Bytes)}"));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { HistoricoTexto.Text = e.Message; }
    }
}

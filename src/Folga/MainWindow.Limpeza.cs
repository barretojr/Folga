using System.Windows;
using Folga.Core;

namespace Folga;

public sealed class LinhaRegra(Achado achado, Action mudou) : Notifica
{
    private bool _marcada = achado.Regra.MarcadaPorPadrao && achado.Abertos.Length == 0;

    public Achado Achado { get; } = achado;
    public bool Marcada { get => _marcada; set { if (Mudar(ref _marcada, value)) mudou(); } }
    public bool PodeMarcar => Achado.Abertos.Length == 0;
    public string Titulo => Achado.Regra.Nome;

    /// <summary>Cabeçalho do grupo, com o total; preenchido depois da análise.</summary>
    public string Grupo { get; set; } = "";

    public string Local
    {
        get
        {
            var primeiro = Achado.Arquivos[0];
            // Alguns pacotes trazem datas falsas (1980): não contam como "o mais antigo".
            var datas = Achado.Arquivos.Select(a => a.ModificadoUtc.ToLocalTime()).Where(d => d.Year >= 2000).DefaultIfEmpty(DateTime.Now).ToList();
            int pastas = Achado.Arquivos.Select(a => a.Raiz).Distinct(StringComparer.OrdinalIgnoreCase).Count();
            return $"{primeiro.Raiz}{(pastas > 1 ? $" e mais {pastas - 1}" : "")} · de {datas.Min():dd/MM/yy} a {datas.Max():dd/MM/yy} · " +
                   $"maior arquivo {Formato.Bytes(Achado.Arquivos.Max(a => a.Tamanho))}";
        }
    }
    public string Impacto => Achado.Regra.Impacto;
    public string Tamanho => Formato.Bytes(Achado.Bytes);
    public string Quantos => Achado.Arquivos.Count == 1 ? "1 arquivo" : $"{Achado.Arquivos.Count:N0} arquivos";
    public string Aviso => Achado.Abertos.Length > 0
        ? $"Feche antes e analise de novo: {string.Join(", ", Achado.Abertos)}"
        : Achado.Regra.Risco == Risco.Seguro ? "" : "Marque só se não se importar de baixar ou gerar de novo.";
    public Visibility AvisoVisivel => Aviso.Length > 0 ? Visibility.Visible : Visibility.Collapsed;

    public string Categoria => Achado.Regra.Id.Contains("temp", StringComparison.OrdinalIgnoreCase) ||
                               Achado.Regra.Id.Contains("partial-downloads", StringComparison.OrdinalIgnoreCase)
        ? "Arquivos temporários"
        : Achado.Regra.Categoria switch
        {
            "system" => "Arquivos do Windows",
            "browser" => "Navegadores",
            "application" => "Programas",
            "development" => "Desenvolvimento",
            "ai" => "Inteligência artificial",
            "container" => "Contêineres",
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
            // Grupos do maior para o menor; dentro deles, os itens também.
            var grupos = _regras.GroupBy(l => l.Categoria).OrderByDescending(Somar).ToList();
            foreach (var g in grupos)
                foreach (var linha in g)
                    linha.Grupo = $"{g.Key}  ·  {Formato.Bytes(Somar(g))}  ·  {g.Sum(l => l.Achado.Arquivos.Count):N0} arquivos";
            _regras = grupos.SelectMany(g => g).ToList();
            var vista = new System.Windows.Data.ListCollectionView(_regras);
            vista.GroupDescriptions.Add(new System.Windows.Data.PropertyGroupDescription(nameof(LinhaRegra.Grupo)));
            ListaRegras.ItemsSource = vista;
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

        Ocupado(true);
        var janela = new Andamento(this, "Limpando");
        var passos = marcadas.Select(l => janela.Passo($"{l.Achado.Regra.Nome} ({l.Tamanho})")).ToList();
        int total = Math.Max(1, marcadas.Sum(l => l.Achado.Arquivos.Count)), vistos = 0;
        long liberados = 0;
        string atual = "";
        janela.Ler = () => ((double)Volatile.Read(ref vistos) / total,
                            $"{atual} · {Volatile.Read(ref vistos):N0} de {total:N0} arquivos · {Formato.Bytes(Interlocked.Read(ref liberados))} vistos");
        janela.Show();

        var feitos = new List<Limpado>();
        string? erro = null;
        try
        {
            for (int i = 0; i < marcadas.Count && !janela.Cancelamento.IsCancellationRequested; i++)
            {
                var linha = marcadas[i];
                atual = linha.Achado.Regra.Nome;
                passos[i].Text = "limpando…";
                var r = await Task.Run(() => _limpador.Limpar(linha.Achado, janela.Cancelamento, c =>
                {
                    Interlocked.Increment(ref vistos);
                    Interlocked.Add(ref liberados, c.Tamanho);
                }));
                feitos.Add(r);
                Historico.Anotar(r);
                passos[i].Text = r.Status == StatusLimpeza.Bloqueado ? "pulado: app aberto"
                    : r.Falhas > 0 ? $"{Formato.Bytes(r.Bytes)}, {r.Falhas:N0} em uso" : $"{Formato.Bytes(r.Bytes)} liberados";
            }
        }
        catch (Exception ex) { erro = ex.Message; }

        string resumo = $"Liberados {Formato.Bytes(feitos.Sum(f => f.Bytes))} em {feitos.Sum(f => f.Apagados):N0} arquivos.";
        int falhas = feitos.Sum(f => f.Falhas), mantidos = feitos.Sum(f => f.Mantidos);
        int bloqueadas = feitos.Count(f => f.Status == StatusLimpeza.Bloqueado);
        if (falhas > 0) resumo += $" {falhas:N0} em uso ou sem permissão.";
        if (mantidos > 0) resumo += $" {mantidos:N0} mantidos porque mudaram desde a análise.";
        if (bloqueadas > 0) resumo += $" {bloqueadas} item(ns) pulados porque o app abriu.";
        if (janela.Cancelamento.IsCancellationRequested) resumo += " Cancelado no meio.";
        if (erro != null) resumo += " Parou com erro: " + erro;
        janela.Terminar(resumo + " Não precisa reiniciar o PC.");
        if (!IsLoaded) return; // a janela foi fechada no meio: o que foi feito está no histórico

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

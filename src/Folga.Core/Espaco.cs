namespace Folga.Core;

/// <summary>Pasta na análise de espaço. Guarda só o nome (o caminho é montado quando preciso) para gastar pouca RAM.</summary>
public sealed class NoPasta(string nome, NoPasta? pai)
{
    public string Nome { get; } = nome;
    public NoPasta? Pai { get; } = pai;
    public long Tamanho { get; set; }
    public long Arquivos { get; set; }
    public NoPasta[] Pastas { get; set; } = [];
    public string Caminho => Pai == null ? Nome : Path.Combine(Pai.Caminho, Nome);
}

public sealed record ArquivoGrande(string Caminho, long Tamanho);

public sealed record Analise(NoPasta Raiz, List<ArquivoGrande> Maiores, int Ilegiveis);

/// <summary>Mede o que ocupa espaço. Só lê; não segue atalhos nem conta arquivos que estão só na nuvem.</summary>
public static class Espaco
{
    private const int QuantosMaiores = 100;

    private sealed class Contagem
    {
        public readonly PriorityQueue<string, long> Maiores = new();
        public int Ilegiveis;
        public long Somado;
        private long _piso = -1;
        public void Considerar(FileInfo f, long tamanho)
        {
            // Sem trava e sem montar o caminho para quem não entra na lista.
            if (tamanho <= Interlocked.Read(ref _piso)) return;
            lock (Maiores)
            {
                if (Maiores.Count < QuantosMaiores) Maiores.Enqueue(f.FullName, tamanho);
                else Maiores.EnqueueDequeue(f.FullName, tamanho);
                if (Maiores.Count == QuantosMaiores && Maiores.TryPeek(out _, out long menor)) Interlocked.Exchange(ref _piso, menor);
            }
        }
    }

    public static Analise Analisar(string pasta, CancellationToken ct = default, IProgress<long>? progresso = null)
    {
        var raiz = new NoPasta(Path.GetFullPath(pasta), null);
        var total = new Contagem();
        Descer(raiz, new DirectoryInfo(raiz.Nome), total, 0, ct, progresso);
        var maiores = total.Maiores.UnorderedItems.Select(i => new ArquivoGrande(i.Element, i.Priority))
                                                  .OrderByDescending(a => a.Tamanho).ToList();
        return new Analise(raiz, maiores, total.Ilegiveis);
    }

    /// <summary>Soma os arquivos diretos da pasta e devolve as subpastas a visitar.</summary>
    private static List<(NoPasta No, DirectoryInfo Info)> LerPasta(NoPasta no, DirectoryInfo info, Contagem c)
    {
        var filhas = new List<(NoPasta, DirectoryInfo)>();
        try
        {
            foreach (var item in info.EnumerateFileSystemInfos())
            {
                if (item is DirectoryInfo d)
                {
                    if ((d.Attributes & FileAttributes.ReparsePoint) == 0) filhas.Add((new NoPasta(d.Name, no), d));
                }
                else if (item is FileInfo f)
                {
                    if ((f.Attributes & FileAttributes.ReparsePoint) != 0 || Protecao.SoNaNuvem(f.Attributes)) continue;
                    no.Tamanho += f.Length;
                    no.Arquivos++;
                    c.Considerar(f, f.Length);
                }
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Interlocked.Increment(ref c.Ilegiveis); }
        no.Pastas = filhas.Select(f => f.Item1).ToArray();
        return filhas;
    }

    private const int NiveisEmParalelo = 3;

    private static void Descer(NoPasta no, DirectoryInfo info, Contagem c, int nivel, CancellationToken ct, IProgress<long>? progresso)
    {
        ct.ThrowIfCancellationRequested();
        var filhas = LerPasta(no, info, c);
        progresso?.Report(Interlocked.Add(ref c.Somado, no.Tamanho));
        if (nivel < NiveisEmParalelo && filhas.Count > 1)
            Parallel.ForEach(filhas, new ParallelOptions { MaxDegreeOfParallelism = 4, CancellationToken = ct },
                f => Descer(f.No, f.Info, c, nivel + 1, ct, progresso));
        else
            foreach (var (filho, i) in filhas) Descer(filho, i, c, nivel + 1, ct, progresso);
        foreach (var (filho, _) in filhas)
        {
            no.Tamanho += filho.Tamanho;
            no.Arquivos += filho.Arquivos;
        }
        Array.Sort(no.Pastas, (a, b) => b.Tamanho.CompareTo(a.Tamanho));
    }

    /// <summary>Arquivos diretos de uma pasta, do maior para o menor (lidos só quando a pasta é aberta na tela).</summary>
    public static List<ArquivoGrande> ArquivosDe(string pasta)
    {
        try
        {
            return new DirectoryInfo(pasta).EnumerateFiles()
                .Where(f => (f.Attributes & FileAttributes.ReparsePoint) == 0 && !Protecao.SoNaNuvem(f.Attributes))
                .Select(f => new ArquivoGrande(f.FullName, f.Length))
                .OrderByDescending(a => a.Tamanho).Take(500).ToList();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return []; }
    }
}

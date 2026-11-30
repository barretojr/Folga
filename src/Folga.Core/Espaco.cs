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
        public void Considerar(string caminho, long tamanho)
        {
            if (Maiores.Count < QuantosMaiores) Maiores.Enqueue(caminho, tamanho);
            else if (Maiores.TryPeek(out _, out long menor) && tamanho > menor) Maiores.EnqueueDequeue(caminho, tamanho);
        }
    }

    public static Analise Analisar(string pasta, CancellationToken ct = default, IProgress<long>? progresso = null)
    {
        var raiz = new NoPasta(Path.GetFullPath(pasta), null);
        var total = new Contagem();
        long somado = 0;
        var subpastas = LerPasta(raiz, new DirectoryInfo(raiz.Nome), total);

        var trava = new object();
        Parallel.ForEach(subpastas, new ParallelOptions { MaxDegreeOfParallelism = 4, CancellationToken = ct },
            () => new Contagem(),
            (item, _, local) =>
            {
                Descer(item.No, item.Info, local, ct);
                progresso?.Report(Interlocked.Add(ref somado, item.No.Tamanho));
                return local;
            },
            local =>
            {
                lock (trava)
                {
                    total.Ilegiveis += local.Ilegiveis;
                    foreach (var (c, t) in local.Maiores.UnorderedItems) total.Considerar(c, t);
                }
            });

        foreach (var (no, _) in subpastas) { raiz.Tamanho += no.Tamanho; raiz.Arquivos += no.Arquivos; }
        Array.Sort(raiz.Pastas, (a, b) => b.Tamanho.CompareTo(a.Tamanho));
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
                    c.Considerar(f.FullName, f.Length);
                }
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { c.Ilegiveis++; }
        no.Pastas = filhas.Select(f => f.Item1).ToArray();
        return filhas;
    }

    private static void Descer(NoPasta no, DirectoryInfo info, Contagem c, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        foreach (var (filho, i) in LerPasta(no, info, c))
        {
            Descer(filho, i, c, ct);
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

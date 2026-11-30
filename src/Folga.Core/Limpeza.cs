using System.Diagnostics;
using System.IO.Enumeration;

namespace Folga.Core;

/// <summary>
/// Arquivo visto na análise. Tamanho e data mostram se mudou até a hora de apagar;
/// <paramref name="RaizReal"/> é onde a raiz estava de verdade naquele momento.
/// </summary>
public sealed record Candidato(string Caminho, string Raiz, string RaizReal, long Tamanho, DateTime ModificadoUtc);

public sealed record Achado(Regra Regra, List<Candidato> Arquivos, int Ilegiveis, string[] Abertos)
{
    public long Bytes => Arquivos.Sum(a => a.Tamanho);
}

public enum StatusLimpeza { Limpo, Parcial, Bloqueado, NadaFeito }

public sealed record Limpado(Regra Regra, StatusLimpeza Status, long Bytes, int Apagados, int Mantidos, int Falhas, string[] Abertos);

public sealed class Limpador(Pastas pastas, Func<IReadOnlyList<string>>? imagensAbertas = null, bool? elevado = null)
{
    private const string SemLista = "não foi possível conferir os programas abertos";
    private static readonly TimeSpan Reconferir = TimeSpan.FromSeconds(1);

    private readonly Func<IReadOnlyList<string>> _imagens = imagensAbertas ?? ProcessosAbertos;
    private readonly bool _elevado = elevado ?? Environment.IsPrivilegedProcess;

    /// <summary>Programas da regra que estão abertos. Se não der para saber, conta como aberto.</summary>
    public string[] Abertos(Regra regra)
    {
        if (regra.Processos.Length == 0) return [];
        try
        {
            var abertas = _imagens().ToHashSet(StringComparer.OrdinalIgnoreCase);
            return regra.Processos.Where(abertas.Contains).ToArray();
        }
        catch (Exception) { return [SemLista]; }
    }

    /// <summary>Pastas da regra que existem e podem ser limpas agora.</summary>
    public List<(string Raiz, string Base)> Raizes(Regra regra)
    {
        var achadas = new List<(string Raiz, string Base)>();
        bool doSistema = regra.Id.StartsWith(RegrasDoSistema.Prefixo, StringComparison.Ordinal);
        if (doSistema && !_elevado) return achadas;

        foreach (var onde in regra.Raizes)
        {
            string @base = pastas.De(onde.Base);
            if (!Path.IsPathFullyQualified(@base)) continue;
            @base = Pastas.Normalizar(@base);
            foreach (string raiz in Expandir(@base, onde.Caminho))
            {
                if (!Protecao.RaizPermitida(raiz, regra.Id, pastas) || !Directory.Exists(raiz)) continue;
                if (!Protecao.SemLinks(raiz, _elevado ? Path.GetPathRoot(raiz)! : @base)) continue;
                if (!achadas.Any(a => a.Raiz.Equals(raiz, StringComparison.OrdinalIgnoreCase))) achadas.Add((raiz, @base));
            }
        }
        return achadas;
    }

    public Achado Analisar(Regra regra, CancellationToken ct = default)
    {
        var arquivos = new Dictionary<string, Candidato>(StringComparer.OrdinalIgnoreCase);
        int ilegiveis = 0;
        var agora = DateTime.UtcNow;
        string extraidos = Path.Combine(pastas.Temp, ".net");

        foreach (var (raiz, _) in Raizes(regra))
        {
            if (RemocaoSegura.CaminhoReal(raiz) is not { } real) { ilegiveis++; continue; }
            if (!regra.Id.StartsWith(RegrasDoSistema.Prefixo, StringComparison.Ordinal) &&
                pastas.Pessoais.Concat(pastas.DoSistema).Any(p => Protecao.Dentro(real, p))) continue;

            var pendentes = new Stack<(DirectoryInfo Pasta, int Nivel)>();
            pendentes.Push((new DirectoryInfo(raiz), 1));
            while (pendentes.TryPop(out var item))
            {
                ct.ThrowIfCancellationRequested();
                try
                {
                    foreach (var entrada in item.Pasta.EnumerateFileSystemInfos("*", new EnumerationOptions
                             { AttributesToSkip = 0, IgnoreInaccessible = false }))
                    {
                        ct.ThrowIfCancellationRequested();
                        var atributos = entrada.Attributes;
                        if ((atributos & FileAttributes.ReparsePoint) != 0 || Protecao.SoNaNuvem(atributos)) continue;
                        if (entrada is DirectoryInfo pasta)
                        {
                            if (item.Nivel < regra.Filtro.NiveisMaximos && !Protecao.EhRepositorio(pasta.Name) &&
                                !Protecao.Dentro(pasta.FullName, extraidos))
                                pendentes.Push((pasta, item.Nivel + 1));
                        }
                        else if (entrada is FileInfo arquivo && (atributos & FileAttributes.ReadOnly) == 0 &&
                                 Aceita(regra.Filtro, arquivo, agora) && !EhOProprioPrograma(arquivo.FullName))
                        {
                            arquivos.TryAdd(arquivo.FullName,
                                new Candidato(arquivo.FullName, raiz, real, arquivo.Length, arquivo.LastWriteTimeUtc));
                        }
                    }
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { ilegiveis++; }
            }
        }
        return new Achado(regra, [.. arquivos.Values], ilegiveis, Abertos(regra));
    }

    /// <summary>
    /// Apaga o que a análise achou, conferindo de novo cada raiz, cada pasta no caminho e cada arquivo.
    /// Cancelar interrompe entre um arquivo e outro e devolve o que já foi feito.
    /// </summary>
    public Limpado Limpar(Achado achado, CancellationToken ct = default, Action<Candidato>? andou = null)
    {
        var regra = achado.Regra;
        if (Abertos(regra) is { Length: > 0 } antes)
            return new Limpado(regra, StatusLimpeza.Bloqueado, 0, 0, 0, 0, antes);

        var permitidas = Raizes(regra).Select(r => r.Raiz).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var esvaziadas = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        long bytes = 0;
        int apagados = 0, mantidos = 0, falhas = 0;
        string[] abertos = [];
        var relogio = Stopwatch.StartNew();

        foreach (var c in achado.Arquivos)
        {
            if (ct.IsCancellationRequested) break;
            if (relogio.Elapsed >= Reconferir)
            {
                abertos = Abertos(regra);
                if (abertos.Length > 0) break;
                relogio.Restart();
            }

            switch (Apagar(c, permitidas))
            {
                case Remocao.Apagado:
                    apagados++;
                    bytes += c.Tamanho;
                    for (string? p = Path.GetDirectoryName(c.Caminho);
                         p != null && !p.Equals(c.Raiz, StringComparison.OrdinalIgnoreCase) && Protecao.Dentro(p, c.Raiz);
                         p = Path.GetDirectoryName(p))
                        esvaziadas[p] = Path.Combine(c.RaizReal, Path.GetRelativePath(c.Raiz, p));
                    break;
                case Remocao.Mantido: mantidos++; break;
                case Remocao.Falhou: falhas++; break;
            }
            andou?.Invoke(c);
        }

        foreach (var (pasta, real) in esvaziadas.OrderByDescending(p => p.Key.Length))
            RemocaoSegura.PastaVazia(pasta, real);

        var status = abertos.Length > 0 ? StatusLimpeza.Bloqueado
            : mantidos + falhas == 0 && !ct.IsCancellationRequested && achado.Arquivos.Count > 0 ? StatusLimpeza.Limpo
            : apagados > 0 ? StatusLimpeza.Parcial
            : StatusLimpeza.NadaFeito;
        return new Limpado(regra, status, bytes, apagados, mantidos, falhas, abertos);
    }

    private static Remocao Apagar(Candidato c, HashSet<string> permitidas)
    {
        try
        {
            if (!File.Exists(c.Caminho)) return Remocao.JaNaoExiste;
            if (!permitidas.Contains(c.Raiz) || !Protecao.Dentro(c.Caminho, c.Raiz) ||
                !Protecao.SemLinks(Path.GetDirectoryName(c.Caminho)!, c.Raiz))
                return Remocao.Mantido;
            string esperado = Path.Combine(c.RaizReal, Path.GetRelativePath(c.Raiz, c.Caminho));
            return RemocaoSegura.Arquivo(c.Caminho, esperado, c.Tamanho, c.ModificadoUtc);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return Remocao.Falhou; }
    }

    private static bool Aceita(Filtro filtro, FileInfo arquivo, DateTime agoraUtc) =>
        (filtro.DiasParados == 0 || agoraUtc - arquivo.LastWriteTimeUtc >= TimeSpan.FromDays(filtro.DiasParados)) &&
        (filtro.Nomes.Length == 0 || filtro.Nomes.Any(n => FileSystemName.MatchesSimpleExpression(n, arquivo.Name)));

    private static bool EhOProprioPrograma(string caminho) =>
        caminho.Equals(Environment.ProcessPath, StringComparison.OrdinalIgnoreCase);

    private static IEnumerable<string> Expandir(string @base, string caminho)
    {
        IEnumerable<string> atuais = [@base];
        foreach (string trecho in caminho.Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            string[] opcoes = trecho.Split('|');
            atuais = atuais.SelectMany(pai => opcoes.SelectMany(o => Filhas(pai, o))).ToList();
        }
        return atuais;
    }

    private static IEnumerable<string> Filhas(string pai, string nome)
    {
        if (nome is "." or "..") return [];
        if (!nome.Contains('*')) return [Path.Combine(pai, nome)];
        try
        {
            return Directory.Exists(pai)
                ? new DirectoryInfo(pai).GetDirectories()
                    .Where(d => (d.Attributes & FileAttributes.ReparsePoint) == 0 &&
                                FileSystemName.MatchesSimpleExpression(nome, d.Name))
                    .Select(d => d.FullName).ToArray()
                : [];
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return []; }
    }

    private static string[] ProcessosAbertos()
    {
        var processos = Process.GetProcesses();
        try { return processos.Select(p => p.ProcessName + ".exe").ToArray(); }
        finally { foreach (var p in processos) p.Dispose(); }
    }
}

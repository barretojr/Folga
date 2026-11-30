using System.Diagnostics;
using System.Text.Json;

namespace Folga.Core;

/// <summary>Arquivo visto na análise. Tamanho e data servem para saber se mudou até a hora de apagar.</summary>
public sealed record Candidato(string Caminho, string Raiz, string Base, long Tamanho, DateTime ModificadoUtc);

public sealed record Achado(Regra Regra, List<Candidato> Arquivos, int Ilegiveis, string[] Abertos)
{
    public long Bytes => Arquivos.Sum(a => a.Tamanho);
}

public enum StatusLimpeza { Limpo, Parcial, Bloqueado, NadaFeito }

/// <param name="Mantidos">mudaram desde a análise ou passaram a ser protegidos</param>
/// <param name="Falhas">em uso ou sem permissão</param>
public sealed record Limpado(Regra Regra, StatusLimpeza Status, long Bytes, int Apagados, int Mantidos, int Falhas, string[] Abertos);

public sealed class Limpador(Pastas pastas, Func<IReadOnlyList<string>>? imagensAbertas = null, bool? elevado = null)
{
    private readonly bool _elevado = elevado ?? Environment.IsPrivilegedProcess;

    private readonly Func<IReadOnlyList<string>> _imagens =
        imagensAbertas ?? (() => Processos.Listar().Select(p => p.Imagem).ToList());

    /// <summary>Apps que precisam ser fechados antes desta regra. Se não der para saber, bloqueia.</summary>
    public string[] Abertos(Regra regra)
    {
        if (regra.ProcessosParados.Length == 0) return [];
        IReadOnlyList<string> imagens;
        try { imagens = _imagens(); }
        catch { return ["(não foi possível listar os processos)"]; }
        return imagens.Where(i => regra.ProcessosParados.Any(p =>
                          p.Equals(i, StringComparison.OrdinalIgnoreCase) ||
                          p.Equals(Path.GetFileNameWithoutExtension(i), StringComparison.OrdinalIgnoreCase)))
                      .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    }

    /// <summary>
    /// Caminho de verdade da pasta-base. Como administrador, base com link em qualquer ponto é recusada:
    /// um programa comum poderia apontá-la para uma pasta do sistema.
    /// </summary>
    private string? BaseReal(string @base)
    {
        string? real = RemocaoSegura.CaminhoReal(@base);
        if (real == null || !_elevado) return real;
        return Path.TrimEndingDirectorySeparator(real)
            .Equals(Path.TrimEndingDirectorySeparator(@base), StringComparison.OrdinalIgnoreCase) ? real : null;
    }

    /// <summary>Pastas reais que a regra cobre neste computador.</summary>
    public List<(string Raiz, string Base)> Raizes(Regra regra)
    {
        var vistas = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var lista = new List<(string, string)>();
        foreach (var def in regra.Raizes)
        {
            var partes = def.Modelo.Split('/');
            string @base = pastas.Variavel(partes[0]);
            if (string.IsNullOrEmpty(@base) || (_elevado && BaseReal(@base) == null)) continue;
            string inicio = Path.Combine([@base, .. partes.Skip(1)]);

            IEnumerable<string> candidatas = [inicio];
            if (def.FilhosDiretos)
            {
                if (!Directory.Exists(inicio)) continue;
                try
                {
                    candidatas = new DirectoryInfo(inicio).EnumerateDirectories()
                        .Where(d => (d.Attributes & FileAttributes.ReparsePoint) == 0)
                        .Where(d => def.TodosFilhos ||
                                    def.Nomes.Contains(d.Name, StringComparer.OrdinalIgnoreCase) ||
                                    def.Prefixos.Any(p => d.Name.StartsWith(p, StringComparison.OrdinalIgnoreCase)))
                        .SelectMany(d => def.Sufixos.Select(s => Path.Combine([d.FullName, .. s.Split('/', '\\')])))
                        .ToList();
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { continue; }
            }

            foreach (var c in candidatas)
                if (Directory.Exists(c) && Protecao.RaizPermitida(c, regra.Id, pastas) && Protecao.SemLinks(c, @base) && vistas.Add(c))
                    lista.Add((c, @base));
        }
        return lista;
    }

    /// <summary>Só lê. Não apaga nada.</summary>
    public Achado Analisar(Regra regra, CancellationToken ct = default)
    {
        var arquivos = new List<Candidato>();
        var vistos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int ilegiveis = 0;
        var agora = DateTime.UtcNow;
        int? limite = regra.Filtro.ProfundidadeMaxima;

        foreach (var (raiz, @base) in Raizes(regra))
        {
            var pilha = new Stack<(DirectoryInfo Pasta, int Nivel)>();
            pilha.Push((new DirectoryInfo(raiz), 0));
            while (pilha.Count > 0)
            {
                ct.ThrowIfCancellationRequested();
                var (pasta, nivel) = pilha.Pop();
                try
                {
                    foreach (var item in pasta.EnumerateFileSystemInfos())
                    {
                        if ((item.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                        if (item is DirectoryInfo sub)
                        {
                            if (Protecao.EhRepositorio(sub.Name) || (limite is { } l && nivel + 1 >= l)) continue;
                            // Temp\.net\Folga: bibliotecas que o próprio Folga.exe usa enquanto roda.
                            if (sub.Name.Equals("Folga", StringComparison.OrdinalIgnoreCase) &&
                                pasta.Name.Equals(".net", StringComparison.OrdinalIgnoreCase)) continue;
                            pilha.Push((sub, nivel + 1));
                        }
                        else if (item is FileInfo f)
                        {
                            if (Protecao.SoNaNuvem(f.Attributes) || (f.Attributes & FileAttributes.ReadOnly) != 0) continue;
                            var modificado = f.LastWriteTimeUtc;
                            if (!regra.Filtro.Aceita(Path.GetRelativePath(raiz, f.FullName), modificado, agora)) continue;
                            if (vistos.Add(f.FullName))
                                arquivos.Add(new Candidato(f.FullName, raiz, @base, f.Length, modificado));
                        }
                    }
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { ilegiveis++; }
            }
        }
        return new Achado(regra, arquivos, ilegiveis, Abertos(regra));
    }

    /// <summary>Apaga de vez o que a análise listou, conferindo cada arquivo de novo.</summary>
    public Limpado Limpar(Achado achado, CancellationToken ct = default, Action<Candidato>? andou = null)
    {
        var regra = achado.Regra;
        var abertos = Abertos(regra);
        if (abertos.Length > 0) return new Limpado(regra, StatusLimpeza.Bloqueado, 0, 0, 0, 0, abertos);

        long bytes = 0;
        int apagados = 0, mantidos = 0, falhas = 0;
        var mexidas = new Dictionary<string, Candidato>(StringComparer.OrdinalIgnoreCase); // pasta -> um arquivo dela
        var bases = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        var relogio = Stopwatch.StartNew();

        // Onde "caminho" deveria estar de verdade, partindo da base real.
        string? Esperado(string @base, string caminho)
        {
            if (!bases.TryGetValue(@base, out var real)) bases[@base] = real = BaseReal(@base);
            return real == null ? null : Path.Combine(real, Path.GetRelativePath(@base, caminho));
        }

        foreach (var c in achado.Arquivos)
        {
            if (ct.IsCancellationRequested) break;
            // O app pode ter sido aberto no meio da limpeza.
            if (relogio.ElapsedMilliseconds >= 500)
            {
                relogio.Restart();
                abertos = Abertos(regra);
                if (abertos.Length > 0) break;
            }
            try
            {
                string pasta = Path.GetDirectoryName(c.Caminho)!;
                // Conferido a cada arquivo: a pasta pode ter virado um link depois da análise.
                if (!Protecao.RaizPermitida(c.Raiz, regra.Id, pastas) || !Protecao.Dentro(c.Caminho, c.Raiz) ||
                    (File.Exists(c.Caminho) && !Protecao.SemLinks(pasta, c.Base)) ||
                    Esperado(c.Base, c.Caminho) is not { } esperado)
                { mantidos++; continue; }

                switch (RemocaoSegura.Arquivo(c.Caminho, esperado, c.Tamanho, c.ModificadoUtc))
                {
                    case Remocao.Apagado: apagados++; bytes += c.Tamanho; mexidas[pasta] = c; break;
                    case Remocao.Mantido: mantidos++; break;
                    case Remocao.Falhou: falhas++; break;
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { falhas++; }
            finally { andou?.Invoke(c); } // apagado, mantido ou com falha: conta como visto
        }

        // Remove só as pastas que ficaram vazias por causa da limpeza. A raiz da regra fica.
        foreach (var (pasta, c) in mexidas.OrderByDescending(p => p.Key.Length))
        {
            string atual = pasta;
            while (Protecao.Dentro(atual, c.Raiz) && Esperado(c.Base, atual) is { } esperado &&
                   RemocaoSegura.PastaVazia(atual, esperado))
                atual = Path.GetDirectoryName(atual)!;
        }

        var status = apagados == 0 ? (abertos.Length > 0 ? StatusLimpeza.Bloqueado : StatusLimpeza.NadaFeito)
                   : falhas + mantidos > 0 || abertos.Length > 0 || ct.IsCancellationRequested ? StatusLimpeza.Parcial
                   : StatusLimpeza.Limpo;
        return new Limpado(regra, status, bytes, apagados, mantidos, falhas, abertos);
    }
}

public sealed record RegistroHistorico(DateTime Quando, string Regra, string Nome, string Status, long Bytes, int Apagados, int Mantidos, int Falhas);

public static class Historico
{
    public static string Arquivo => Path.Combine(Config.Pasta, "historico.jsonl");

    public static void Anotar(Limpado l, string? arquivo = null)
    {
        string f = arquivo ?? Arquivo;
        Directory.CreateDirectory(Path.GetDirectoryName(f)!);
        if (!Config.PodeGravar(f)) return;
        var r = new RegistroHistorico(DateTime.Now, l.Regra.Id, l.Regra.Nome, l.Status.ToString(), l.Bytes, l.Apagados, l.Mantidos, l.Falhas);
        File.AppendAllText(f, JsonSerializer.Serialize(r) + Environment.NewLine);
    }

    public static List<RegistroHistorico> Ler(int maximo = 100, string? arquivo = null)
    {
        string f = arquivo ?? Arquivo;
        var lista = new List<RegistroHistorico>();
        if (!File.Exists(f)) return lista;
        foreach (var linha in File.ReadLines(f).Reverse().Take(maximo))
        {
            try { if (JsonSerializer.Deserialize<RegistroHistorico>(linha) is { } r) lista.Add(r); }
            catch (JsonException) { }
        }
        return lista;
    }
}

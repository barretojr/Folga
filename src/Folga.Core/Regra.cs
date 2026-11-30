// Lê o formato de regra do MangoDisk (GPL-3.0, © harry0703). Veja CREDITOS.md.
// Princípio: o que este leitor não entende, ele recusa. Uma regra recusada não apaga nada.
using System.IO.Enumeration;
using System.Reflection;
using System.Text.Json;
using Tomlyn;
using Tomlyn.Model;

namespace Folga.Core;

public enum Risco { Seguro, Recuperavel, AltoImpacto }

public sealed record RaizDef(string Modelo, bool FilhosDiretos, string[] Nomes, string[] Prefixos, bool TodosFilhos, string[] Sufixos);

public sealed record Regra(
    string Id, string Categoria, Risco Risco, bool MarcadaPorPadrao, string[] ProcessosParados,
    IReadOnlyList<RaizDef> Raizes, Filtro Filtro)
{
    public string Nome { get; init; } = Id;
    public string Descricao { get; init; } = "";
    public string Impacto { get; init; } = "";
}

/// <summary>Quais arquivos dentro de uma raiz a regra pega. "relativo" é o caminho a partir da raiz.</summary>
public abstract record Filtro
{
    public abstract bool Aceita(string relativo, DateTime modificadoUtc, DateTime agoraUtc);
    /// <summary>Profundidade máxima que ainda pode casar (null = sem limite).</summary>
    public virtual int? ProfundidadeMaxima => null;

    private static string[] Partes(string relativo) => relativo.Split(['\\', '/'], StringSplitOptions.RemoveEmptyEntries);
    private static bool Contem(string[] lista, string v) => lista.Contains(v, StringComparer.OrdinalIgnoreCase);

    public sealed record Tudo : Filtro
    {
        public override bool Aceita(string r, DateTime m, DateTime a) => true;
    }
    public sealed record Nome(string[] Valores) : Filtro
    {
        public override bool Aceita(string r, DateTime m, DateTime a) => Contem(Valores, Path.GetFileName(r));
    }
    public sealed record Padrao(string[] Valores) : Filtro
    {
        public override bool Aceita(string r, DateTime m, DateTime a) =>
            Valores.Any(p => FileSystemName.MatchesSimpleExpression(p, Path.GetFileName(r), ignoreCase: true));
    }
    public sealed record Extensao(string[] Valores) : Filtro
    {
        public override bool Aceita(string r, DateTime m, DateTime a)
        {
            string ext = Path.GetExtension(r).TrimStart('.');
            return ext.Length > 0 && Valores.Any(v => v.TrimStart('.').Equals(ext, StringComparison.OrdinalIgnoreCase));
        }
    }
    public sealed record Segmento(string[] Valores) : Filtro
    {
        public override bool Aceita(string r, DateTime m, DateTime a) => Partes(r).Any(s => Contem(Valores, s));
    }
    public sealed record MaisVelhoQue(int Dias) : Filtro
    {
        public override bool Aceita(string r, DateTime m, DateTime a) => a - m >= TimeSpan.FromDays(Dias);
    }
    public sealed record AteProfundidade(int Niveis) : Filtro
    {
        public override bool Aceita(string r, DateTime m, DateTime a) => Partes(r).Length <= Niveis;
        public override int? ProfundidadeMaxima => Niveis;
    }
    public sealed record Todos(Filtro[] Itens) : Filtro
    {
        public override bool Aceita(string r, DateTime m, DateTime a) => Itens.All(i => i.Aceita(r, m, a));
        public override int? ProfundidadeMaxima => Itens.Min(i => i.ProfundidadeMaxima);
    }
    public sealed record Algum(Filtro[] Itens) : Filtro
    {
        public override bool Aceita(string r, DateTime m, DateTime a) => Itens.Any(i => i.Aceita(r, m, a));
    }
    public sealed record Nao(Filtro Item) : Filtro
    {
        public override bool Aceita(string r, DateTime m, DateTime a) => !Item.Aceita(r, m, a);
    }
}

public sealed record Catalogacao(List<Regra> Regras, List<string> Recusadas);

public static class LeitorDeRegras
{
    private static readonly string[] Variaveis = ["home", "temp", "local_app_data", "roaming_app_data", "program_data"];

    /// <summary>Regras embutidas no programa, com nomes e descrições em português.</summary>
    public static Catalogacao Embutidas()
    {
        var asm = Assembly.GetExecutingAssembly();
        var textos = new Dictionary<string, Dictionary<string, string>>();
        using (var s = asm.GetManifestResourceStream("textos.json"))
            if (s != null) textos = JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, string>>>(s) ?? textos;

        var regras = new List<Regra>();
        var recusadas = new List<string>();
        foreach (var nome in asm.GetManifestResourceNames().Where(n => n.StartsWith("Regras/") && n.EndsWith(".toml")).Order())
        {
            try
            {
                using var leitor = new StreamReader(asm.GetManifestResourceStream(nome)!);
                var r = Ler(leitor.ReadToEnd());
                if (textos.TryGetValue(r.Id, out var t))
                    r = r with
                    {
                        Nome = t.GetValueOrDefault("name") is { Length: > 0 } n ? n : r.Id,
                        Descricao = t.GetValueOrDefault("description") ?? "",
                        Impacto = t.GetValueOrDefault("impact") ?? "",
                    };
                regras.Add(r);
            }
            catch (Exception e) { recusadas.Add($"{nome}: {e.Message}"); }
        }
        return new Catalogacao(regras, recusadas);
    }

    public static Regra Ler(string toml)
    {
        var t = Toml.ToModel(toml);
        Conhecidas(t, "regra", "id", "schema_version", "rule_version", "platform", "category", "risk", "default_selected",
                   "recommended_selected", "required_stopped_processes", "applicability", "roots", "matcher", "execution", "verification");
        if (Inteiro(t, "schema_version") != 3) throw new FormatException("versão de formato não suportada");
        if (Texto(t, "platform") != "windows") throw new FormatException("regra de outro sistema");

        var verificacao = Tabela(t, "verification");
        if (Texto(verificacao, "lifecycle") is not ("verified" or "stable" or "deprecated"))
            throw new FormatException("regra não verificada");

        var execucao = Tabela(t, "execution");
        Conhecidas(execucao, "execution", "kind", "requires_app_close");
        // deleteWholeRoot é tratado como apagar o conteúdo: a pasta raiz sempre fica.
        if (Texto(execucao, "kind") is not ("deleteMatchingContents" or "deleteWholeRoot"))
            throw new FormatException("forma de apagar desconhecida");

        var risco = Texto(t, "risk") switch
        {
            "safe" => Risco.Seguro,
            "recoverable" => Risco.Recuperavel,
            "highImpact" => Risco.AltoImpacto,
            var x => throw new FormatException($"risco desconhecido: {x}"),
        };

        if (t["roots"] is not TomlTableArray raizes || raizes.Count == 0) throw new FormatException("sem pastas");

        return new Regra(
            Texto(t, "id"), Texto(t, "category"), risco,
            risco == Risco.Seguro && Booleano(t, "default_selected"),
            Textos(t, "required_stopped_processes"),
            raizes.Select(LerRaiz).ToList(),
            LerFiltro(Tabela(t, "matcher")));
    }

    private static RaizDef LerRaiz(TomlTable r)
    {
        Conhecidas(r, "roots", "template", "kind", "child_names", "child_prefixes", "include_all_children", "suffixes", "verified_rebuildable");
        string modelo = Texto(r, "template");
        var partes = modelo.Split('/');
        if (!Variaveis.Any(v => partes[0] == "${" + v + "}")) throw new FormatException($"pasta sem variável controlada: {modelo}");
        foreach (var p in partes.Skip(1)) ValidarNome(p);

        bool filhos = r.TryGetValue("kind", out var k) && (string)k switch
        {
            "childDirectories" => true,
            var x => throw new FormatException($"tipo de pasta desconhecido: {x}"),
        };
        var nomes = Textos(r, "child_names");
        var prefixos = Textos(r, "child_prefixes");
        bool todos = r.ContainsKey("include_all_children") && Booleano(r, "include_all_children");
        var sufixos = Textos(r, "suffixes");
        if (filhos && (sufixos.Length == 0 || (!todos && nomes.Length == 0 && prefixos.Length == 0)))
            throw new FormatException("pastas filhas sem seleção");
        foreach (var s in sufixos) foreach (var p in s.Split('/', '\\')) ValidarNome(p);
        return new RaizDef(modelo, filhos, nomes, prefixos, todos, sufixos);
    }

    private static void ValidarNome(string p)
    {
        if (p.Length == 0 || p == "." || p == ".." || p.IndexOfAny(['*', '?', ':', '\\', '$']) >= 0)
            throw new FormatException($"trecho de caminho inválido: '{p}'");
    }

    private static Filtro LerFiltro(TomlTable m)
    {
        string tipo = Texto(m, "kind");
        string[] Valores()
        {
            Conhecidas(m, "matcher", "kind", "values");
            var v = Textos(m, "values");
            return v.Length > 0 ? v : throw new FormatException("filtro sem valores");
        }
        int Positivo(string chave)
        {
            Conhecidas(m, "matcher", "kind", chave);
            long n = Inteiro(m, chave);
            return n > 0 && n < 100_000 ? (int)n : throw new FormatException($"{chave} inválido");
        }
        Filtro[] Itens()
        {
            Conhecidas(m, "matcher", "kind", "items");
            var itens = m["items"] switch
            {
                TomlArray a => a.Cast<TomlTable>().Select(LerFiltro).ToArray(),
                TomlTableArray a => a.Select(LerFiltro).ToArray(),
                _ => [],
            };
            return itens.Length > 0 ? itens : throw new FormatException("filtro composto vazio");
        }

        switch (tipo)
        {
            case "all": Conhecidas(m, "matcher", "kind"); return new Filtro.Tudo();
            case "nameEquals": return new Filtro.Nome(Valores());
            case "nameGlob": return new Filtro.Padrao(Valores());
            case "extensionIn": return new Filtro.Extensao(Valores());
            case "pathSegmentIn": return new Filtro.Segmento(Valores());
            case "olderThan": return new Filtro.MaisVelhoQue(Positivo("days"));
            case "maxDepth": return new Filtro.AteProfundidade(Positivo("depth"));
            case "allOf": return new Filtro.Todos(Itens());
            case "anyOf": return new Filtro.Algum(Itens());
            case "not": Conhecidas(m, "matcher", "kind", "item"); return new Filtro.Nao(LerFiltro(Tabela(m, "item")));
            default: throw new FormatException($"filtro desconhecido: {tipo}");
        }
    }

    private static void Conhecidas(TomlTable t, string onde, params string[] chaves)
    {
        foreach (var k in t.Keys)
            if (!chaves.Contains(k)) throw new FormatException($"campo desconhecido em {onde}: {k}");
    }

    private static T Valor<T>(TomlTable t, string k) =>
        t.TryGetValue(k, out var v) && v is T x ? x : throw new FormatException($"campo ausente ou inválido: {k}");
    private static string Texto(TomlTable t, string k) => Valor<string>(t, k);
    private static long Inteiro(TomlTable t, string k) => Valor<long>(t, k);
    private static bool Booleano(TomlTable t, string k) => Valor<bool>(t, k);
    private static TomlTable Tabela(TomlTable t, string k) => Valor<TomlTable>(t, k);
    private static string[] Textos(TomlTable t, string k) =>
        t.TryGetValue(k, out var v) ? ((TomlArray)v).Cast<string>().ToArray() : [];
}

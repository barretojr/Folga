using System.Text.RegularExpressions;

namespace Folga.Core;

/// <summary>Quais abas a resposta da IA manda abrir ("aba Limpeza"), na ordem em que aparecem.</summary>
public static class AbasCitadas
{
    public static List<(string Nome, string Aba)> De(string texto, IEnumerable<(string Nome, string Aba)> abas)
    {
        string limpo = texto.Replace("*", "").Replace("`", "");
        return abas.Select(a => (a, Onde: Regex.Match(limpo, $@"\baba\s+{Regex.Escape(a.Nome)}\b", RegexOptions.IgnoreCase)))
                   .Where(x => x.Onde.Success).OrderBy(x => x.Onde.Index).Select(x => x.a).ToList();
    }
}

using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace Folga.Core;

/// <summary>
/// Jogos Unity guardam preferências em HKCU\Software\empresa\jogo, com um código no fim do nome
/// ("ShadowQuality_h2692908302"). Só mexe em números que já existem.
/// </summary>
internal static class RegistroDoUnity
{
    private static readonly Regex Nome = new(@"^(.+)_h\d+$", RegexOptions.Compiled);

    public static bool Existe(string chave)
    {
        using var k = Registry.CurrentUser.OpenSubKey(chave);
        return k?.GetValueNames().Any(n => n.StartsWith("ShadowQuality_h", StringComparison.Ordinal)) == true;
    }

    /// <summary>Mesmo formato do leitor de arquivos: (seção vazia, nome sem o código) → valor.</summary>
    public static Dictionary<(string, string), string> Ler(string chave)
    {
        var valores = new Dictionary<(string, string), string>();
        using var k = Registry.CurrentUser.OpenSubKey(chave);
        foreach (var nome in k?.GetValueNames() ?? [])
            // O Unity grava números quebrados como DWORD de 8 bytes, que o Windows devolve como long: não são opções.
            if (Nome.Match(nome) is { Success: true } m && k!.GetValue(nome) is int valor)
                valores[("", m.Groups[1].Value)] = valor.ToString(CultureInfo.InvariantCulture);
        return valores;
    }

    public static void Gravar(string chave, Dictionary<string, string> novos)
    {
        using var k = Registry.CurrentUser.OpenSubKey(chave, writable: true)
                      ?? throw new IOException("As opções do jogo não estão mais no registro.");
        foreach (var nome in k.GetValueNames())
            if (Nome.Match(nome) is { Success: true } m && novos.TryGetValue(m.Groups[1].Value, out var v) &&
                k.GetValue(nome) is int)
                k.SetValue(nome, int.Parse(v, CultureInfo.InvariantCulture), RegistryValueKind.DWord);
    }
}
using System.Text.RegularExpressions;

namespace Folga.Core;

/// <summary>
/// folga://entrar/código, que o site usa para abrir o app já conectado. O link só leva o código: o servidor é sempre o
/// do próprio app. Quem recebe o link deixa o código num arquivo para o Folga que já está aberto retirar.
/// </summary>
public static partial class LinkDoApp
{
    public static bool EhLink(string argumento) => argumento.StartsWith("folga:", StringComparison.OrdinalIgnoreCase);

    public static string? Codigo(string link) => Formato().Match(link) is { Success: true } m ? m.Groups[1].Value : null;

    public static void Deixar(string codigo, string? arquivo = null)
    {
        string f = Arquivo(arquivo);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(f)!);
            if (Config.PodeGravar(f)) File.WriteAllText(f, codigo);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    /// <returns>o código, uma vez só; o que ficou esquecido por mais de 2 minutos já venceu no servidor</returns>
    public static string? Retirar(string? arquivo = null)
    {
        string f = Arquivo(arquivo);
        try
        {
            if (!File.Exists(f)) return null;
            bool recente = DateTime.UtcNow - File.GetLastWriteTimeUtc(f) < TimeSpan.FromMinutes(2);
            string texto = File.ReadAllText(f);
            File.Delete(f);
            return recente ? Codigo("folga://entrar/" + texto) : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
    }

    private static string Arquivo(string? arquivo) => arquivo ?? Path.Combine(Config.Pasta, "link.txt");

    [GeneratedRegex(@"^folga://entrar/([A-Za-z0-9_-]{43})/?\z", RegexOptions.IgnoreCase)]
    private static partial Regex Formato();
}

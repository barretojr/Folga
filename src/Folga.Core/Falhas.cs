using System.Text;
using System.Text.RegularExpressions;

namespace Folga.Core;

/// <summary>
/// Relatórios de erro do próprio Folga. Ficam só neste PC, sem nome de usuário nem do computador, e só saem daqui
/// se a pessoa copiar e enviar, ou ligar o envio (veja Telemetria).
/// </summary>
public static class Falhas
{
    private const int Guardados = 10;

    public static string PastaPadrao => Path.Combine(Config.Pasta, "falhas");

    public static string Limpar(string texto, string? perfil = null, string? usuario = null, string? computador = null)
    {
        perfil ??= Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        usuario ??= Environment.UserName;
        computador ??= Environment.MachineName;
        if (perfil.Length > 3) texto = texto.Replace(perfil, "%USERPROFILE%", StringComparison.OrdinalIgnoreCase);
        texto = Regex.Replace(texto, @"([A-Za-z]:\\Users\\)[^\\\r\n""]+", "$1<usuario>", RegexOptions.IgnoreCase);
        foreach (var (nome, troca) in new[] { (usuario, "<usuario>"), (computador, "<computador>") })
            if (nome.Length >= 3) texto = Regex.Replace(texto, $@"\b{Regex.Escape(nome)}\b", troca, RegexOptions.IgnoreCase);
        return texto;
    }

    /// <returns>o arquivo gravado, ou null se nem isso deu (nunca lança: já se está tratando um erro)</returns>
    public static string? Registrar(Exception erro, string origem, string contexto, string? pasta = null)
    {
        try
        {
            pasta ??= PastaPadrao;
            Directory.CreateDirectory(pasta);
            var texto = new StringBuilder()
                .AppendLine($"Quando: {DateTime.Now:yyyy-MM-dd HH:mm:ss}")
                .AppendLine($"Onde: {origem}")
                .AppendLine(contexto)
                .AppendLine()
                .AppendLine(erro.ToString());
            string arquivo = Path.Combine(pasta, $"{DateTime.Now:yyyyMMdd-HHmmss-fff}.txt");
            if (!Config.PodeGravar(arquivo)) return null;
            File.WriteAllText(arquivo, Limpar(texto.ToString()));
            foreach (var velho in Listar(pasta).Skip(Guardados)) File.Delete(velho);
            return arquivo;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
    }

    /// <summary>Do mais novo para o mais antigo.</summary>
    public static List<string> Listar(string? pasta = null)
    {
        pasta ??= PastaPadrao;
        return Directory.Exists(pasta) ? Directory.GetFiles(pasta, "*.txt").OrderDescending().ToList() : [];
    }

    public static void Descartar(string? pasta = null)
    {
        foreach (var f in Listar(pasta))
            try { File.Delete(f); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}

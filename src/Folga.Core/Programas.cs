using Microsoft.Win32;

namespace Folga.Core;

/// <param name="DaMaquina">registrado para todos (só administrador grava): o desinstalador pode ser chamado direto</param>
public sealed record ProgramaInstalado(string Nome, string Pasta, string Desinstalar, bool DaMaquina);

public static class Programas
{
    private const string Chave = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";

    public static List<ProgramaInstalado> Listar()
    {
        var lista = new List<ProgramaInstalado>();
        foreach (var (hive, visao) in new[] { (RegistryHive.LocalMachine, RegistryView.Registry64),
                     (RegistryHive.LocalMachine, RegistryView.Registry32), (RegistryHive.CurrentUser, RegistryView.Registry64) })
        {
            try
            {
                using var raiz = RegistryKey.OpenBaseKey(hive, visao);
                using var chave = raiz.OpenSubKey(Chave);
                foreach (var nomeDaChave in chave?.GetSubKeyNames() ?? [])
                {
                    using var k = chave!.OpenSubKey(nomeDaChave);
                    string Campo(string n) => k?.GetValue(n) as string ?? "";
                    string nome = Campo("DisplayName"), comando = Campo("UninstallString");
                    if (nome.Length == 0 || comando.Length == 0 || k?.GetValue("SystemComponent") is 1) continue;
                    string pasta = Campo("InstallLocation").Trim().Trim('"');
                    if (pasta.Length == 0) pasta = PastaDoIcone(Campo("DisplayIcon"));
                    if (!Path.IsPathFullyQualified(pasta)) continue;
                    lista.Add(new(nome, Pastas.Normalizar(pasta), comando, hive == RegistryHive.LocalMachine));
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException or ArgumentException) { }
        }
        return lista;
    }

    private static string PastaDoIcone(string icone)
    {
        string arquivo = icone.Split(',')[0].Trim().Trim('"');
        if (!arquivo.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || !Path.IsPathFullyQualified(arquivo)) return "";
        // Ícone guardado em cache do Windows não diz onde o programa mora.
        if (arquivo.Contains(@"\Package Cache\", StringComparison.OrdinalIgnoreCase) ||
            arquivo.Contains(@"\Windows\", StringComparison.OrdinalIgnoreCase)) return "";
        return Path.GetDirectoryName(arquivo) ?? "";
    }

    /// <summary>
    /// O programa dono de um caminho: a pasta dele é o caminho ou contém o caminho. Em Program Files vale também
    /// a pasta do fabricante que guarda um programa só (BraveSoftware\Brave-Browser\Application).
    /// </summary>
    public static ProgramaInstalado? Dono(string caminho, IEnumerable<ProgramaInstalado> programas, Pastas pastas)
    {
        var validos = programas.Where(p => !ProtecaoDaTela.Protegido(p.Pasta, pastas)).ToList();
        var acima = validos.Where(p => Protecao.Dentro(caminho, p.Pasta)).MaxBy(p => p.Pasta.Length);
        if (acima != null || !ProtecaoDaTela.EmProgramFiles(caminho) || ProtecaoDaTela.Protegido(caminho, pastas)) return acima;
        var abaixo = validos.Where(p => Protecao.Dentro(p.Pasta, caminho)).DistinctBy(p => p.Nome).Take(2).ToList();
        return abaixo.Count == 1 ? abaixo[0] : null;
    }

    /// <summary>Separa o programa dos argumentos, sem passar pelo cmd. Nulo quando não dá para confiar.</summary>
    public static (string Programa, string Argumentos)? Comando(string desinstalar, string system32)
    {
        string c = Environment.ExpandEnvironmentVariables(desinstalar).Trim();
        int fim = c.StartsWith('"') ? c.IndexOf('"', 1) : c.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
        if (fim < 0) return null;
        string programa = c.StartsWith('"') ? c[1..fim] : c[..(fim + 4)];
        string argumentos = c[(c.StartsWith('"') ? fim + 1 : fim + 4)..].Trim();
        if (Path.GetFileName(programa).Equals("msiexec.exe", StringComparison.OrdinalIgnoreCase))
        {
            programa = Path.Combine(system32, "msiexec.exe");
            argumentos = argumentos.Replace("/I{", "/X{", StringComparison.OrdinalIgnoreCase);
        }
        return Path.IsPathFullyQualified(programa) && programa.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
            ? (programa, argumentos) : null;
    }
}

namespace Folga.Core;

/// <summary>O que a tela Espaço nunca deixa apagar, mesmo com confirmação.</summary>
public static class ProtecaoDaTela
{
    private static readonly HashSet<string> DaRaiz = new(StringComparer.OrdinalIgnoreCase)
    {
        "Program Files", "Program Files (x86)", "ProgramData", "Users", "Windows", "WindowsApps", "Recovery",
        "System Volume Information", "$RECYCLE.BIN", "pagefile.sys", "hiberfil.sys", "swapfile.sys",
    };

    // Destas não se apaga nada, em nenhum nível.
    private static readonly HashSet<string> DoWindows = new(StringComparer.OrdinalIgnoreCase)
        { "Windows", "WindowsApps", "Recovery", "Boot", "EFI", "System Volume Information", "$RECYCLE.BIN" };

    private static readonly HashSet<string> Intocaveis = new(StringComparer.OrdinalIgnoreCase)
        { ".git", ".hg", ".svn", ".ssh", ".gnupg", ".aws", ".azure", ".kube" };

    public static bool Protegido(string caminho, Pastas pastas, params string[] doFolga)
    {
        string alvo = Pastas.Normalizar(caminho);
        string raiz = Path.GetPathRoot(alvo) ?? "";
        if (alvo.Length <= raiz.Length) return true;

        var partes = alvo[raiz.Length..].Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries);
        if (partes.Length == 1 && DaRaiz.Contains(partes[0])) return true;
        if (DoWindows.Contains(partes[0])) return true;
        if (pastas.ProgramData.Length > 0 && Protecao.Dentro(alvo, Path.Combine(pastas.ProgramData, "Microsoft"))) return true;
        if (partes[^1].Equals("Common Files", StringComparison.OrdinalIgnoreCase) ||
            partes[^1].Equals("WindowsApps", StringComparison.OrdinalIgnoreCase) || partes.Any(Intocaveis.Contains)) return true;
        if (Protecao.Dentro(alvo, pastas.Windows)) return true;

        // A própria pasta, ou uma acima dela. O que está dentro (um arquivo em Documentos) pode.
        string? usuarios = pastas.Home.Length > 0 ? Path.GetDirectoryName(pastas.Home) : null;
        if (usuarios != null && string.Equals(Path.GetDirectoryName(alvo), usuarios, StringComparison.OrdinalIgnoreCase)) return true;
        return pastas.Pessoais.Concat(pastas.DoSistema).Concat(doFolga)
            .Concat([pastas.Home, pastas.LocalAppData, pastas.RoamingAppData, pastas.ProgramData, pastas.Downloads])
            .Any(p => p.Length > 0 && Protecao.Dentro(p, alvo));
    }

    public static bool EmProgramFiles(string caminho) =>
        caminho.Split('\\').Any(p => p.Equals("Program Files", StringComparison.OrdinalIgnoreCase) ||
                                     p.Equals("Program Files (x86)", StringComparison.OrdinalIgnoreCase));
}

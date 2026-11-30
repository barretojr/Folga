// Listas de pastas protegidas baseadas no MangoDisk (GPL-3.0, © harry0703). Veja CREDITOS.md.
namespace Folga.Core;

/// <summary>Pastas-base que as regras podem usar. Os testes trocam por pastas de mentira.</summary>
public sealed record Pastas(string Home, string Temp, string LocalAppData, string RoamingAppData, string ProgramData)
{
    /// <summary>Pastas pessoais: nenhuma limpeza entra nelas.</summary>
    public IReadOnlyList<string> Pessoais { get; init; } = [];
    public string Downloads => Path.Combine(Home, "Downloads");
    /// <summary>Pasta do Windows: só as regras de administrador, com caminhos fixos, entram nela.</summary>
    public string Windows { get; init; } = "";
    /// <summary>Pastas do sistema que nunca podem ser o alvo de uma limpeza.</summary>
    public IReadOnlyList<string> DoSistema { get; init; } = [];

    public static Pastas Atuais()
    {
        static string E(Environment.SpecialFolder f) => Environment.GetFolderPath(f);
        return new Pastas(
            E(Environment.SpecialFolder.UserProfile),
            Normalizar(Path.GetTempPath()),
            E(Environment.SpecialFolder.LocalApplicationData),
            E(Environment.SpecialFolder.ApplicationData),
            E(Environment.SpecialFolder.CommonApplicationData))
        {
            Windows = E(Environment.SpecialFolder.Windows),
            Pessoais =
            [
                E(Environment.SpecialFolder.MyDocuments), E(Environment.SpecialFolder.DesktopDirectory),
                E(Environment.SpecialFolder.MyPictures), E(Environment.SpecialFolder.MyVideos),
                E(Environment.SpecialFolder.MyMusic),
            ],
            DoSistema =
            [
                E(Environment.SpecialFolder.Windows), E(Environment.SpecialFolder.System),
                E(Environment.SpecialFolder.ProgramFiles), E(Environment.SpecialFolder.ProgramFilesX86),
            ],
        };
    }

    /// <summary>Expande nomes curtos (NOMELO~1) e tira a barra do fim.</summary>
    public static string Normalizar(string caminho)
    {
        string c = Path.TrimEndingDirectorySeparator(Path.GetFullPath(caminho));
        if (!c.Contains('~')) return c;
        var sb = new System.Text.StringBuilder(1024);
        return GetLongPathName(c, sb, sb.Capacity) is > 0 and < 1024 ? sb.ToString() : c;
    }

    [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    private static extern int GetLongPathName(string curto, System.Text.StringBuilder longo, int tamanho);

    public string Variavel(string nome) => nome switch
    {
        "${home}" => Home,
        "${temp}" => Temp,
        "${local_app_data}" => LocalAppData,
        "${roaming_app_data}" => RoamingAppData,
        "${program_data}" => ProgramData,
        "${windows}" => Windows,
        _ => throw new FormatException($"variável desconhecida: {nome}"),
    };
}

public static class Protecao
{
    private static readonly HashSet<string> RaizesDoPerfil = new(StringComparer.OrdinalIgnoreCase)
    {
        ".ansible", ".aws", ".azure", ".config", ".docker", ".env", ".gcloud", ".git-credentials", ".gnupg", ".idea",
        ".kube", ".netrc", ".password-store", ".ssh", ".vscode", "backup", "backups", "box", "code",
        "creative cloud files", "dev", "dropbox", "google drive", "icloud drive", "my virtual machines", "nextcloud",
        "onedrive", "owncloud", "projects", "repos", "repositories", "saved games", "source", "src", "sync",
        "virtualbox vms", "vms", "workspace", "workspaces",
    };

    private static readonly HashSet<string> Repositorio = new(StringComparer.OrdinalIgnoreCase) { ".git", ".hg", ".svn", ".bzr" };

    public static bool EhRepositorio(string nome) => Repositorio.Contains(nome);

    /// <summary>caminho é filho (em qualquer nível) de pasta.</summary>
    public static bool Dentro(string caminho, string pasta)
    {
        if (string.IsNullOrEmpty(pasta)) return false;
        string p = Path.TrimEndingDirectorySeparator(pasta) + Path.DirectorySeparatorChar;
        return Path.GetFullPath(caminho).StartsWith(p, StringComparison.OrdinalIgnoreCase);
    }

    private static bool Igual(string a, string b) =>
        a.Length > 0 && b.Length > 0 &&
        Path.TrimEndingDirectorySeparator(a).Equals(Path.TrimEndingDirectorySeparator(b), StringComparison.OrdinalIgnoreCase);

    /// <summary>Uma pasta pode ser raiz de limpeza?</summary>
    public static bool RaizPermitida(string raiz, string regraId, Pastas pastas)
    {
        if (!Path.IsPathFullyQualified(raiz)) return false;
        string r = Path.TrimEndingDirectorySeparator(Path.GetFullPath(raiz));
        if (Igual(r, Path.GetPathRoot(r) ?? "")) return false;

        // Regras de administrador: só e exatamente as pastas escritas no programa.
        if (regraId.StartsWith(RegrasDoSistema.Prefixo, StringComparison.Ordinal))
            return RegrasDoSistema.Raizes(regraId, pastas).Any(x => Igual(r, x));

        // Única exceção dentro de Downloads: downloads parciais abandonados (o filtro da regra restringe).
        bool parciais = regraId == "system.stale-partial-downloads" && Igual(r, pastas.Downloads);

        // Nunca uma pasta inteira importante, nem algo acima dela.
        string[] importantes =
        [
            pastas.Home, pastas.LocalAppData, pastas.RoamingAppData, pastas.ProgramData, pastas.Downloads,
            .. pastas.Pessoais, .. pastas.DoSistema,
        ];
        foreach (var i in importantes)
        {
            if (parciais && Igual(i, pastas.Downloads)) continue;
            if (Igual(r, i) || Dentro(i, r)) return false;
        }
        if (pastas.Pessoais.Any(p => Dentro(r, p))) return false;
        if (Dentro(r, pastas.Downloads)) return false;
        if (pastas.DoSistema.Any(s => Dentro(r, s))) return false;

        var partes = r.Split(Path.DirectorySeparatorChar);
        if (partes.Any(EhRepositorio)) return false;
        if (Dentro(r, pastas.Home))
        {
            string primeiro = Path.GetRelativePath(pastas.Home, r).Split(Path.DirectorySeparatorChar)[0];
            if (RaizesDoPerfil.Contains(primeiro) || primeiro.StartsWith("OneDrive - ", StringComparison.OrdinalIgnoreCase))
                return false;
        }
        return true;
    }

    /// <summary>
    /// Nenhuma pasta abaixo de "base" até "pasta" (inclusive) é atalho, junção ou espelho de nuvem.
    /// Evita que a limpeza siga um link para fora do lugar.
    /// </summary>
    public static bool SemLinks(string pasta, string @base)
    {
        string b = Path.TrimEndingDirectorySeparator(@base);
        string atual = Path.TrimEndingDirectorySeparator(pasta);
        while (atual.Length > b.Length)
        {
            try { if ((File.GetAttributes(atual) & FileAttributes.ReparsePoint) != 0) return false; }
            catch { return false; }
            atual = Path.GetDirectoryName(atual) ?? "";
        }
        return atual.Equals(b, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Arquivo que só existe na nuvem (OneDrive etc.).</summary>
    public static bool SoNaNuvem(FileAttributes a) =>
        (a & (FileAttributes.Offline | (FileAttributes)0x400000 /* RECALL_ON_DATA_ACCESS */)) != 0;
}

namespace Folga.Core;

/// <summary>Pastas conhecidas do computador. Os testes montam um de mentira.</summary>
public sealed record Pastas(string Home, string Temp, string LocalAppData, string RoamingAppData, string ProgramData)
{
    public IReadOnlyList<string> Pessoais { get; init; } = [];
    public IReadOnlyList<string> DoSistema { get; init; } = [];
    public string Windows { get; init; } = "";
    public string Downloads => Path.Combine(Home, "Downloads");

    public string De(PastaBase pasta) => pasta switch
    {
        PastaBase.Local => LocalAppData,
        PastaBase.Roaming => RoamingAppData,
        PastaBase.ProgramData => ProgramData,
        PastaBase.Temp => Temp,
        PastaBase.Downloads => Downloads,
        PastaBase.Windows => Windows,
        _ => throw new ArgumentOutOfRangeException(nameof(pasta)),
    };

    public static Pastas Atuais()
    {
        static string De(Environment.SpecialFolder pasta)
        {
            string caminho = Environment.GetFolderPath(pasta);
            return caminho.Length == 0 ? "" : Normalizar(caminho);
        }

        static string[] Varias(params Environment.SpecialFolder[] pastas) =>
            pastas.Select(De).Where(c => c.Length > 0).ToArray();

        return new Pastas(De(Environment.SpecialFolder.UserProfile), Normalizar(Path.GetTempPath()),
                          De(Environment.SpecialFolder.LocalApplicationData), De(Environment.SpecialFolder.ApplicationData),
                          De(Environment.SpecialFolder.CommonApplicationData))
        {
            Pessoais = Varias(Environment.SpecialFolder.MyDocuments, Environment.SpecialFolder.DesktopDirectory,
                              Environment.SpecialFolder.MyPictures, Environment.SpecialFolder.MyMusic,
                              Environment.SpecialFolder.MyVideos, Environment.SpecialFolder.Favorites),
            DoSistema = Varias(Environment.SpecialFolder.Windows, Environment.SpecialFolder.ProgramFiles,
                               Environment.SpecialFolder.ProgramFilesX86),
            Windows = De(Environment.SpecialFolder.Windows),
        };
    }

    public static string Normalizar(string caminho) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(caminho));
}

public static class Protecao
{
    private const FileAttributes AbrirBaixa = (FileAttributes)0x00040000, LerBaixa = (FileAttributes)0x00400000;

    private static readonly HashSet<string> Repositorios = new(StringComparer.OrdinalIgnoreCase) { ".git", ".hg", ".svn" };
    private static readonly HashSet<string> Segredos = new(StringComparer.OrdinalIgnoreCase)
        { ".ssh", ".gnupg", ".aws", ".azure", ".kube" };

    private static readonly string[] GuardamDeTudo =
        ["Microsoft", "Microsoft/Windows", "Packages", "Programs"];

    public static bool EhRepositorio(string nome) => Repositorios.Contains(nome);

    /// <summary>O caminho é a própria pasta ou está dentro dela.</summary>
    public static bool Dentro(string caminho, string pasta)
    {
        if (caminho.Length == 0 || pasta.Length == 0) return false;
        string c = Pastas.Normalizar(caminho), p = Pastas.Normalizar(pasta);
        if (c.Equals(p, StringComparison.OrdinalIgnoreCase)) return true;
        if (!Path.EndsInDirectorySeparator(p)) p += Path.DirectorySeparatorChar;
        return c.StartsWith(p, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Decide se uma pasta pode ser alvo de limpeza. Regras comuns só alcançam AppData, ProgramData e Temp;
    /// as de administrador, só as próprias pastas fixas.
    /// </summary>
    public static bool RaizPermitida(string raiz, string regraId, Pastas pastas)
    {
        if (!Path.IsPathFullyQualified(raiz)) return false;
        string alvo = Pastas.Normalizar(raiz);
        if (Igual(alvo, Path.GetPathRoot(alvo)!)) return false;

        if (regraId.StartsWith(RegrasDoSistema.Prefixo, StringComparison.Ordinal))
            return RegrasDoSistema.Raizes(regraId, pastas).Any(r => Igual(alvo, r));

        if (alvo.Split(Path.DirectorySeparatorChar).Any(t => Repositorios.Contains(t) || Segredos.Contains(t))) return false;
        if (pastas.DoSistema.Any(s => Dentro(alvo, s)) || Dentro(alvo, pastas.Windows)) return false;
        if (pastas.Pessoais.Any(p => Dentro(alvo, p) || Dentro(p, alvo))) return false;

        string[] amplas = [pastas.Home, pastas.LocalAppData, pastas.RoamingAppData, pastas.ProgramData];
        if (amplas.Any(a => Dentro(a, alvo))) return false;

        if (regraId == LeitorDeRegras.DownloadsParciais && Igual(alvo, pastas.Downloads)) return true;
        if (Dentro(alvo, pastas.Downloads) || Dentro(pastas.Downloads, alvo)) return false;

        foreach (string @base in new[] { pastas.LocalAppData, pastas.RoamingAppData, pastas.ProgramData })
            if (GuardamDeTudo.Any(g => Igual(alvo, Path.Combine([@base, .. g.Split('/')])))) return false;

        return Dentro(alvo, pastas.Temp) || Dentro(alvo, pastas.LocalAppData) ||
               Dentro(alvo, pastas.RoamingAppData) || Dentro(alvo, pastas.ProgramData);
    }

    /// <summary>
    /// Confere que, de <paramref name="pasta"/> subindo até <paramref name="base"/> (sem contar a base),
    /// todas as pastas existem e nenhuma é link ou junção. Na dúvida, devolve false.
    /// </summary>
    public static bool SemLinks(string pasta, string @base)
    {
        if (!Dentro(pasta, @base)) return false;
        try
        {
            for (string? atual = Pastas.Normalizar(pasta); atual != null; atual = Path.GetDirectoryName(atual))
            {
                if (Igual(atual, @base)) return true;
                var atributos = File.GetAttributes(atual);
                if ((atributos & FileAttributes.Directory) == 0 || (atributos & FileAttributes.ReparsePoint) != 0) return false;
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return false;
    }

    /// <summary>Arquivo que está só na nuvem: ler ou apagar faria o Windows baixar ou apagar também lá.</summary>
    public static bool SoNaNuvem(FileAttributes a) => (a & (FileAttributes.Offline | AbrirBaixa | LerBaixa)) != 0;

    private static bool Igual(string a, string b) =>
        b.Length > 0 && Pastas.Normalizar(a).Equals(Pastas.Normalizar(b), StringComparison.OrdinalIgnoreCase);
}

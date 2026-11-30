namespace Folga.Core;

/// <summary>
/// Limpezas que exigem administrador. As pastas são fixas, e <see cref="Protecao"/> não aceita nenhuma outra
/// dentro do Windows.
/// </summary>
public static class RegrasDoSistema
{
    public const string Prefixo = "admin.";

    private static readonly (Regra Regra, PastaBase Base, string[] Pastas)[] Fixas =
    [
        (Nova("temp-do-windows", "Temporários do Windows", "Só o que está parado há 7 dias ou mais.", 7, marcada: true),
         PastaBase.Windows, ["Temp"]),
        (Nova("temp-de-servicos", "Temporários dos serviços do Windows", "Só o que está parado há 7 dias ou mais.", 7, marcada: true),
         PastaBase.Windows, ["SystemTemp"]),
        (Nova("despejos-do-windows", "Despejos de travamento do Windows",
              "Servem para investigar telas azuis e falhas de driver. Só os de 14 dias ou mais.", 14, marcada: false, "*.dmp"),
         PastaBase.Windows, ["Minidump", "LiveKernelReports"]),
        (Nova("relatorios-de-erro", "Relatórios de erro de todos os usuários", "Só os de 7 dias ou mais.", 7, marcada: true),
         PastaBase.ProgramData, ["Microsoft/Windows/WER/ReportArchive", "Microsoft/Windows/WER/ReportQueue"]),
    ];

    public static List<Regra> Todas() => Fixas.Select(f => f.Regra with
    {
        Raizes = f.Pastas.Select(p => new Onde(f.Base, p)).ToArray(),
    }).ToList();

    public static IEnumerable<string> Raizes(string id, Pastas pastas) =>
        from f in Fixas
        where f.Regra.Id == id
        from p in f.Pastas
        let @base = pastas.De(f.Base)
        where @base.Length > 0
        select Path.Combine([@base, .. p.Split('/')]);

    private static Regra Nova(string id, string nome, string impacto, int dias, bool marcada, params string[] nomes) =>
        new(Prefixo + id, "system", nome, impacto)
        {
            Risco = marcada ? Risco.Seguro : Risco.Recuperavel,
            MarcadaPorPadrao = marcada,
            Filtro = new() { DiasParados = dias, Nomes = nomes },
        };
}

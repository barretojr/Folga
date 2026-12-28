namespace Folga.Core;

/// <summary>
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
        (Nova("windows-update", "Downloads do Windows Update",
              "Instaladores de atualização já baixados, parados há 10 dias ou mais. O Windows baixa de novo se precisar.", 10, marcada: true),
         PastaBase.Windows, ["SoftwareDistribution/Download"]),
        (Nova("entrega-otimizada", "Cache da Otimização de Entrega",
              "Cópias de atualizações que o Windows guarda para repassar a outros PCs.", 7, marcada: true),
         PastaBase.Windows, ["ServiceProfiles/NetworkService/AppData/Local/Microsoft/Windows/DeliveryOptimization/Cache"]),
        (Nova("instaladores-da-nvidia", "Instaladores de driver da NVIDIA",
              "Sobras de drivers já instalados. O driver em uso não é tocado.", 14, marcada: false),
         PastaBase.ProgramData, ["NVIDIA Corporation/Downloader"]),
        (Nova("extracao-de-drivers", "Pastas de instalação de driver (NVIDIA e AMD)",
              "O que o instalador do driver descompactou no disco do Windows. O driver em uso não é tocado.", 14, marcada: false),
         PastaBase.Disco, ["NVIDIA/DisplayDriver", "AMD"]),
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

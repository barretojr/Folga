namespace Folga.Core;

/// <summary>
/// Limpezas que só funcionam como administrador. Ficam no código (e não em arquivos de regra) para que
/// as pastas do sistema alcançáveis sejam exatamente estas. Os 7 dias de carência dos temporários seguem o MangoDisk.
/// </summary>
public static class RegrasDoSistema
{
    public const string Prefixo = "admin.";

    private static readonly Dictionary<string, string[]> Modelos = new()
    {
        ["admin.temp-do-windows"] = ["${windows}/Temp"],
        ["admin.temp-do-sistema"] = ["${windows}/SystemTemp"],
        ["admin.despejos-de-travamento"] = ["${windows}/Minidump", "${windows}/LiveKernelReports"],
        ["admin.relatorios-de-erro"] =
        [
            "${program_data}/Microsoft/Windows/WER/ReportArchive",
            "${program_data}/Microsoft/Windows/WER/ReportQueue",
            "${program_data}/Microsoft/Windows/WER/Temp",
        ],
    };

    /// <summary>Pastas reais de uma regra neste computador (vazio se o id não existe).</summary>
    public static IEnumerable<string> Raizes(string id, Pastas pastas)
    {
        if (!Modelos.TryGetValue(id, out var modelos)) yield break;
        foreach (var modelo in modelos)
        {
            var partes = modelo.Split('/');
            string @base = pastas.Variavel(partes[0]);
            if (@base.Length > 0) yield return Path.Combine([@base, .. partes.Skip(1)]);
        }
    }

    public static List<Regra> Todas() =>
    [
        Nova("admin.temp-do-windows", Risco.Seguro, new Filtro.MaisVelhoQue(7),
             "Temporários do Windows (todos os usuários)",
             "Só arquivos parados há mais de 7 dias. Os que estão em uso são ignorados."),
        Nova("admin.temp-do-sistema", Risco.Seguro, new Filtro.MaisVelhoQue(7),
             "Temporários dos serviços do sistema",
             "Só arquivos parados há mais de 7 dias."),
        Nova("admin.despejos-de-travamento", Risco.Recuperavel,
             new Filtro.Todos([new Filtro.Extensao(["dmp"]), new Filtro.MaisVelhoQue(14)]),
             "Despejos de memória de travamentos",
             "Servem para investigar tela azul e travamentos. Apague se não está investigando nada."),
        Nova("admin.relatorios-de-erro", Risco.Seguro, new Filtro.MaisVelhoQue(7),
             "Relatórios de erro do Windows (todos os usuários)",
             "Registros de falhas já ocorridas, com mais de 7 dias."),
    ];

    private static Regra Nova(string id, Risco risco, Filtro filtro, string nome, string impacto) =>
        new(id, "system", risco, risco == Risco.Seguro, [],
            Modelos[id].Select(m => new RaizDef(m, false, [], [], false, [])).ToList(), filtro)
        { Nome = nome, Impacto = impacto };
}

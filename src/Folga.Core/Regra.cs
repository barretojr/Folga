namespace Folga.Core;

public enum Risco { Seguro, Recuperavel }

public enum PastaBase { Local, Roaming, ProgramData, Temp, Downloads, Windows }

/// <summary>
/// Onde uma regra procura. Cada trecho do caminho, separado por "/", pode ter alternativas ("a|b") e curingas.
/// </summary>
public sealed record Onde(PastaBase Base, string Caminho = "");

public sealed record Filtro
{
    public int DiasParados { get; init; }
    public int NiveisMaximos { get; init; } = int.MaxValue;
    public string[] Nomes { get; init; } = [];
}

public sealed record Regra(string Id, string Categoria, string Nome, string Impacto)
{
    public Risco Risco { get; init; } = Risco.Recuperavel;
    public bool MarcadaPorPadrao { get; init; }
    public string[] Processos { get; init; } = [];
    public Onde[] Raizes { get; init; } = [];
    public Filtro Filtro { get; init; } = new();
}

namespace Folga.Core;

public sealed record Loja(string Nome, string? PastaDoCliente, IReadOnlyList<string> PastasDeJogos,
                          string? Executavel = null, string? ArgumentoDeSaida = null);

public sealed record Biblioteca(IReadOnlyList<Loja> Lojas, IReadOnlyList<Jogo> Jogos)
{
    public static Biblioteca Vazia { get; } = new([], []);

    public bool EhDeJogo(string caminho) =>
        Jogos.Any(j => Protecao.Dentro(caminho, j.Pasta)) ||
        Lojas.Any(l => l.PastasDeJogos.Any(p => Protecao.Dentro(caminho, p)));

    public Loja? DoCliente(string? caminho) =>
        caminho == null || EhDeJogo(caminho) ? null
        : Lojas.FirstOrDefault(l => l.PastaDoCliente != null && Protecao.Dentro(caminho, l.PastaDoCliente));
}

namespace Folga.Core;

/// <summary>Uma loja de jogos encontrada neste PC, com o que ela mesma informa sobre onde está instalada.</summary>
/// <param name="PastaDoCliente">pasta do launcher; null se não foi possível descobrir</param>
/// <param name="PastasDeJogos">pastas em que tudo é jogo, mesmo o que não aparece na lista</param>
/// <param name="ArgumentoDeSaida">com o que chamar o <paramref name="Executavel"/> para o launcher sair sozinho</param>
public sealed record Loja(string Nome, string? PastaDoCliente, IReadOnlyList<string> PastasDeJogos,
                          string? Executavel = null, string? ArgumentoDeSaida = null);

public sealed record Biblioteca(IReadOnlyList<Loja> Lojas, IReadOnlyList<Jogo> Jogos)
{
    public static Biblioteca Vazia { get; } = new([], []);

    public bool EhDeJogo(string caminho) =>
        Jogos.Any(j => Protecao.Dentro(caminho, j.Pasta)) ||
        Lojas.Any(l => l.PastasDeJogos.Any(p => Protecao.Dentro(caminho, p)));

    /// <summary>A loja cujo launcher é este programa. Um jogo instalado dentro da pasta dela não conta.</summary>
    public Loja? DoCliente(string? caminho) =>
        caminho == null || EhDeJogo(caminho) ? null
        : Lojas.FirstOrDefault(l => l.PastaDoCliente != null && Protecao.Dentro(caminho, l.PastaDoCliente));
}

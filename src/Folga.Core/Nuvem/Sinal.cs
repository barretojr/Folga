namespace Folga.Core;

/// <summary>O que chega pela conexão aberta com o servidor: só o assunto e, no som, a hora do toque e o hash.</summary>
public sealed record Sinal(string Tipo, long Toque = 0, string? Som = null)
{
    /// <returns>null para batida de conexão viva, linha vazia ou assunto desconhecido</returns>
    public static Sinal? Ler(string linha)
    {
        if (!linha.StartsWith("data: ", StringComparison.Ordinal)) return null;
        var partes = linha[6..].Split(' ');
        return partes switch
        {
            ["versao" or "aviso"] => new Sinal(partes[0]),
            ["som", var quando] when long.TryParse(quando, out long toque) && toque > 0 => new Sinal("som", toque),
            ["som", var quando, var hash] when long.TryParse(quando, out long toque) && toque > 0 => new Sinal("som", toque, hash),
            _ => null,
        };
    }

    /// <summary>Quanto esperar para ligar de novo: dobra até 5 minutos, com um sorteio para não voltarem todos juntos.</summary>
    /// <param name="sorteio">de 0 a 1</param>
    public static TimeSpan Espera(int tentativas, double sorteio) =>
        TimeSpan.FromSeconds(Math.Min(5 * Math.Pow(2, Math.Clamp(tentativas - 1, 0, 6)), 300) * (1 + sorteio / 2));
}

namespace Folga.Core;

/// <summary>
/// O som que o dono do projeto toca de brincadeira. O servidor só manda a hora do botão; o som é este, feito aqui.
/// Só vale para quem ligou a opção.
/// </summary>
public static class Brincadeira
{
    private const int PorSegundo = 22050;

    /// <param name="toque">hora do botão, em ms desde 1970; zero quando nunca foi apertado</param>
    /// <param name="idade">há quanto tempo, pelo relógio do servidor</param>
    public static bool DeveTocar(bool ligada, long toque, long ultimoOuvido, TimeSpan idade, DateTime? tocouEm, DateTime agora) =>
        ligada && toque > ultimoOuvido && idade < TimeSpan.FromMinutes(30) &&
        Atualizacao.HoraDeProcurar(tocouEm, agora, TimeSpan.FromHours(1)); // botão apertado sem parar não vira tormento

    /// <summary>Assobio de desenho animado: sobe, desce e treme. WAV de 16 bits, um canal.</summary>
    public static byte[] Som()
    {
        const double segundos = 1.4;
        int amostras = (int)(PorSegundo * segundos);
        using var memoria = new MemoryStream();
        using (var w = new BinaryWriter(memoria))
        {
            w.Write("RIFF"u8); w.Write(36 + amostras * 2); w.Write("WAVEfmt "u8);
            w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(PorSegundo); w.Write(PorSegundo * 2); w.Write((short)2); w.Write((short)16);
            w.Write("data"u8); w.Write(amostras * 2);
            double fase = 0;
            for (int i = 0; i < amostras; i++)
            {
                double t = (double)i / amostras;
                double frequencia = 300 + 1100 * Math.Sin(Math.PI * t) + 60 * Math.Sin(2 * Math.PI * 14 * t * segundos);
                fase += 2 * Math.PI * frequencia / PorSegundo;
                double volume = Math.Min(1, Math.Min(t, 1 - t) * 20); // sem estalo no começo e no fim
                w.Write((short)(Math.Sin(fase) * volume * 9000));
            }
        }
        return memoria.ToArray();
    }
}

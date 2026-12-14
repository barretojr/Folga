using System.Buffers.Binary;

namespace Folga.Core;

/// <summary>
/// O som que o dono do projeto toca de brincadeira: o assobio feito aqui ou um WAV cadastrado no painel.
/// Vem ligada e a pessoa desliga em Ajustes.
/// </summary>
public static class Brincadeira
{
    private const int PorSegundo = 22050, Teto = 9000; // o pico do assobio: som gravado alto demais não estoura no ouvido
    public const int MaiorArquivo = 512 * 1024;

    /// <summary>
    /// Confere um som vindo de fora (PCM de 16 bits, até 5 s), baixa o volume se preciso e devolve um WAV só com o
    /// cabeçalho e as amostras: é isso que chega ao Windows.
    /// </summary>
    /// <returns>null quando o arquivo não é aceito</returns>
    public static byte[]? Preparar(byte[] a)
    {
        ReadOnlySpan<byte> s = a;
        if (a.Length < 44 || a.Length > MaiorArquivo || !s[..4].SequenceEqual("RIFF"u8) || !s[8..12].SequenceEqual("WAVE"u8)) return null;
        short canais = 0;
        int taxa = 0;
        for (int p = 12; p + 8 <= a.Length;)
        {
            var nome = s.Slice(p, 4);
            uint tamanho = BinaryPrimitives.ReadUInt32LittleEndian(s[(p + 4)..]);
            if (tamanho > a.Length - p - 8) return null;
            var dados = s.Slice(p + 8, (int)tamanho);
            if (nome.SequenceEqual("fmt "u8))
            {
                if (tamanho < 16 || BinaryPrimitives.ReadInt16LittleEndian(dados) != 1 || BinaryPrimitives.ReadInt16LittleEndian(dados[14..]) != 16)
                    return null;
                canais = BinaryPrimitives.ReadInt16LittleEndian(dados[2..]);
                taxa = BinaryPrimitives.ReadInt32LittleEndian(dados[4..]);
                if (canais is < 1 or > 2 || taxa is < 8000 or > 48000) return null;
            }
            else if (nome.SequenceEqual("data"u8))
                return canais > 0 && tamanho > 0 && tamanho % (canais * 2) == 0 && tamanho <= (long)taxa * canais * 2 * 5
                    ? Montar(canais, taxa, Amostras(dados))
                    : null;
            p += 8 + (int)tamanho + (int)(tamanho & 1);
        }
        return null;
    }

    private static short[] Amostras(ReadOnlySpan<byte> dados)
    {
        var amostras = new short[dados.Length / 2];
        int pico = 0;
        for (int i = 0; i < amostras.Length; i++)
        {
            amostras[i] = BinaryPrimitives.ReadInt16LittleEndian(dados[(i * 2)..]);
            pico = Math.Max(pico, Math.Abs((int)amostras[i]));
        }
        if (pico > Teto)
            for (int i = 0; i < amostras.Length; i++) amostras[i] = (short)(amostras[i] * Teto / pico);
        return amostras;
    }

    private static byte[] Montar(short canais, int taxa, short[] amostras)
    {
        using var memoria = new MemoryStream();
        using (var w = new BinaryWriter(memoria))
        {
            w.Write("RIFF"u8); w.Write(36 + amostras.Length * 2); w.Write("WAVEfmt "u8);
            w.Write(16); w.Write((short)1); w.Write(canais); w.Write(taxa); w.Write(taxa * canais * 2); w.Write((short)(canais * 2)); w.Write((short)16);
            w.Write("data"u8); w.Write(amostras.Length * 2);
            foreach (short amostra in amostras) w.Write(amostra);
        }
        return memoria.ToArray();
    }

    /// <param name="toque">hora do botão, em ms desde 1970; zero quando nunca foi apertado</param>
    /// <param name="idade">há quanto tempo, pelo relógio do servidor</param>
    public static bool DeveTocar(bool ligada, long toque, long ultimoOuvido, TimeSpan idade, DateTime? tocouEm, DateTime agora) =>
        ligada && toque > ultimoOuvido && idade < TimeSpan.FromSeconds(60) && // som velho não toca depois
        Atualizacao.HoraDeProcurar(tocouEm, agora, TimeSpan.FromSeconds(10)); // botão apertado sem parar não vira metralhadora

    /// <summary>Assobio de desenho animado: sobe, desce e treme. WAV de 16 bits, um canal.</summary>
    public static byte[] Som()
    {
        const double segundos = 1.4;
        var amostras = new short[(int)(PorSegundo * segundos)];
        double fase = 0;
        for (int i = 0; i < amostras.Length; i++)
        {
            double t = (double)i / amostras.Length;
            double frequencia = 300 + 1100 * Math.Sin(Math.PI * t) + 60 * Math.Sin(2 * Math.PI * 14 * t * segundos);
            fase += 2 * Math.PI * frequencia / PorSegundo;
            double volume = Math.Min(1, Math.Min(t, 1 - t) * 20); // sem estalo no começo e no fim
            amostras[i] = (short)(Math.Sin(fase) * volume * 9000);
        }
        return Montar(1, PorSegundo, amostras);
    }
}

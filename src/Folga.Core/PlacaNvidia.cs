using System.Globalization;

namespace Folga.Core;

/// <summary>Como a placa NVIDIA está ligada, pelo nvidia-smi que vem com o driver. AMD e Intel ficam de fora.</summary>
/// <param name="Bar1Mb">janela da memória de vídeo que o processador enxerga</param>
public sealed record PlacaNvidia(int Linhas, int LinhasMaximas, int Bar1Mb, int VramMb)
{
    /// <summary>Sem Resizable BAR a janela fica em 256 MB. Null quando o driver não informa.</summary>
    public bool? ReBar => Bar1Mb <= 0 || VramMb <= 0 ? null : Bar1Mb > 256;

    public static PlacaNvidia? Ler()
    {
        string programa = Path.Combine(Environment.SystemDirectory, "nvidia-smi.exe");
        if (!File.Exists(programa)) return null;
        var (codigo, linha) = Comando.Rodar(programa,
            "--id=0 --query-gpu=pcie.link.width.current,pcie.link.width.max,memory.total --format=csv,noheader,nounits");
        var (codigoBar, detalhe) = Comando.Rodar(programa, "--id=0 -q -d MEMORY");
        return codigo == 0 ? Interpretar(linha, codigoBar == 0 ? detalhe : "") : null;
    }

    public static PlacaNvidia? Interpretar(string csv, string memoria)
    {
        var campos = csv.Split('\n')[0].Split(',', StringSplitOptions.TrimEntries);
        if (campos.Length < 3) return null;
        static int Numero(string s) => int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) ? n : 0;

        // Bloco "BAR1 Memory Usage": a primeira linha "Total" depois do título.
        int bar = 0;
        int inicio = memoria.IndexOf("BAR1", StringComparison.Ordinal);
        if (inicio >= 0 && System.Text.RegularExpressions.Regex.Match(memoria[inicio..], @"Total\s*:\s*(\d+)\s*MiB") is { Success: true } m)
            bar = Numero(m.Groups[1].Value);
        return new PlacaNvidia(Numero(campos[0]), Numero(campos[1]), bar, Numero(campos[2]));
    }
}

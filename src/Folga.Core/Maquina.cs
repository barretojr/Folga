using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace Folga.Core;

/// <param name="Nivel">0 a 4, como em <see cref="AjusteDeJogo.Niveis"/></param>
/// <param name="Limite">o que segurou o nível abaixo do que a placa de vídeo daria, se algo segurou</param>
public sealed record Recomendacao(int Nivel, string? Limite);

/// <summary>
/// O hardware deste PC e o nível gráfico que faz sentido para ele. É uma estimativa pelo modelo da placa,
/// processador, memória e resolução: não mede o desempenho.
/// </summary>
public sealed record Maquina(string Gpu, long VramBytes, int Threads, long RamBytes, int Largura, int Altura, int Hertz)
{
    private const string Adaptadores = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}";

    public static Maquina Ler()
    {
        var (gpu, vram) = MelhorPlaca(Placas());
        var tela = Monitores.Principal();
        return new Maquina(gpu, vram, Environment.ProcessorCount, Memoria.Ler().Total, tela.Largura, tela.Altura, tela.Atual);
    }

    /// <summary>Nome e memória de vídeo de cada placa, pelo registro (não precisa de administrador).</summary>
    private static List<(string Nome, long Vram)> Placas()
    {
        var placas = new List<(string, long)>();
        using var classe = Registry.LocalMachine.OpenSubKey(Adaptadores);
        foreach (var sub in classe?.GetSubKeyNames().Where(n => n.Length == 4 && n.All(char.IsDigit)) ?? [])
        {
            try
            {
                using var k = classe!.OpenSubKey(sub);
                if (k?.GetValue("DriverDesc") is not string nome || nome.Contains("Microsoft", StringComparison.OrdinalIgnoreCase)) continue;
                long vram = Numero(k.GetValue("HardwareInformation.qwMemorySize")) ?? Numero(k.GetValue("HardwareInformation.MemorySize")) ?? 0;
                placas.Add((nome, vram));
            }
            catch (System.Security.SecurityException) { }
        }
        return placas;

        static long? Numero(object? v) => v switch
        {
            long l => l,
            int i => (uint)i,
            byte[] { Length: >= 8 } b => BitConverter.ToInt64(b),
            byte[] { Length: >= 4 } b => BitConverter.ToUInt32(b),
            _ => null,
        };
    }

    /// <summary>Com vídeo integrado e placa dedicada juntos, vale a mais forte.</summary>
    public static (string Nome, long Vram) MelhorPlaca(IReadOnlyList<(string Nome, long Vram)> placas) =>
        placas.Count == 0 ? ("", 0) : placas.OrderByDescending(p => Indice(p.Nome, p.Vram)).ThenByDescending(p => p.Vram).First();

    /// <summary>Força aproximada da placa de vídeo, com a RTX 3060 valendo 100.</summary>
    public static double Indice(string nome, long vram)
    {
        string n = Regex.Replace(nome.ToUpperInvariant(), @"\((R|TM)\)", "");
        double extra = Regex.IsMatch(n, @"\bXTX\b") ? 1.25 : Regex.IsMatch(n, @"\b(TI|SUPER|XT)\b|\dTI\b") ? 1.15 : 1.0;
        if (Regex.IsMatch(n, @"LAPTOP|MOBILE|MAX-Q|\b\d{4}M\b")) extra *= 0.75;

        // NVIDIA: GTX 1060, GTX 1660, RTX 3060, RTX 4070...
        var m = Regex.Match(n, @"\b(?:GTX|RTX)\s*(\d{2})(\d{2})");
        if (m.Success)
        {
            int geracao = int.Parse(m.Groups[1].Value), classe = int.Parse(m.Groups[2].Value);
            double baseDaClasse = classe switch { >= 90 => 260, >= 80 => 200, >= 70 => 145, >= 60 => 100, >= 50 => 60, _ => 35 };
            double fator = geracao switch { < 10 => 0.4, 10 => 0.6, < 20 => 0.62, < 30 => 0.8, < 40 => 1.0, < 50 => 1.2, _ => 1.4 };
            return baseDaClasse * fator * extra;
        }

        // AMD com quatro dígitos: RX 5700, 6600, 7800 XT, 9070 XT...
        m = Regex.Match(n, @"\bRX\s*(\d)(\d)(\d)\d");
        if (m.Success)
        {
            int geracao = m.Groups[1].Value[0] - '0';
            // Na série 9000 a classe está no terceiro dígito (9060, 9070).
            int classe = geracao == 9 ? m.Groups[3].Value[0] - '0' : m.Groups[2].Value[0] - '0';
            double baseDaClasse = classe switch { >= 9 => 210, 8 => 175, 7 => 135, 6 => 95, 5 => 55, _ => 35 };
            double fator = geracao switch { 5 => 0.85, 6 => 1.0, 7 => 1.15, 9 => 1.55, _ => 1.0 };
            return baseDaClasse * fator * extra;
        }
        if (Regex.IsMatch(n, @"\bRX\s*(4|5)\d0\b")) return 48 * extra;      // RX 470, 580...
        if (Regex.IsMatch(n, @"\bARC\b.*\bA3")) return 35;
        if (Regex.IsMatch(n, @"\bARC\b.*\bA[57]")) return 85;
        if (Regex.IsMatch(n, @"\bARC\b.*\bB5")) return 110;

        // Vídeo integrado.
        if (Regex.IsMatch(n, @"\b(UHD|IRIS)\b|HD GRAPHICS|VEGA \d{1,2} GRAPHICS|RADEON( VEGA)? GRAPHICS|\b[6-8]\d0M\b")) return 18;

        // Modelo que o Folga não conhece: estima pela memória de vídeo, sem exagerar.
        double gb = vram / 1073741824.0;
        return gb switch { < 3 => 20, < 5 => 45, < 7 => 70, < 11 => 95, < 15 => 120, _ => 150 };
    }

    public Recomendacao Recomendar()
    {
        // Mais pontos na tela pedem mais da placa.
        double pontos = Largura > 0 && Altura > 0 ? (double)Largura * Altura : 1920 * 1080;
        double indice = Indice(Gpu, VramBytes) * Math.Pow(1920 * 1080 / pontos, 0.6);
        int nivel = indice switch { < 35 => 0, < 65 => 1, < 95 => 2, < 160 => 3, _ => 4 };

        double vram = VramBytes / 1073741824.0, ram = RamBytes / 1073741824.0;
        string? limite = null;
        void Teto(int maximo, string motivo) { if (nivel > maximo) (nivel, limite) = (maximo, motivo); }
        if (Threads <= 4) Teto(1, $"processador com {Threads} threads");
        else if (Threads <= 8) Teto(3, $"processador com {Threads} threads");
        // A memória informada é um pouco menor que a do pente (o sistema reserva uma parte).
        if (ram < 7) Teto(1, "menos de 8 GB de RAM");
        else if (ram < 11) Teto(2, "8 GB de RAM");
        if (vram is > 0 and < 3.5) Teto(1, "pouca memória de vídeo");
        return new Recomendacao(nivel, limite);
    }

    public string Descrever() =>
        $"{(Gpu.Length > 0 ? Gpu : "Placa de vídeo não identificada")}" +
        (VramBytes >= 1L << 30 ? $" ({VramBytes / 1073741824.0:0} GB)" : "") +
        $" · {Threads} threads · {RamBytes / 1073741824.0:0} GB de RAM · {Largura}×{Altura} a {Hertz} Hz";
}

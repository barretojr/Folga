using System.Text.Json;
using System.Text.RegularExpressions;

namespace Folga.Core;

public sealed record Peca(string Nome, int Indice, int Vram = 0)
{
    public override string ToString() => Nome;
}

public sealed record Catalogo(string Atualizado, IReadOnlyList<Peca> Processadores, IReadOnlyList<Peca> Placas);

public enum Equilibrio { ProcessadorSeguraMuito, ProcessadorSegura, Equilibrado, PlacaNoLimite, PlacaMuitoNoLimite }

public static class Calculadora
{
    public static readonly (string Nome, int Altura, double Peso)[] Resolucoes =
        [("1920×1080", 1080, 1.0), ("2560×1440", 1440, 0.72), ("3840×2160", 2160, 0.43)];

    private static Catalogo? _catalogo;

    public static Catalogo Catalogo => _catalogo ??= Ler();

    private static Catalogo Ler()
    {
        using var arquivo = typeof(Calculadora).Assembly.GetManifestResourceStream("pecas.json")!;
        return JsonSerializer.Deserialize<Catalogo>(arquivo, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
    }

    public static Peca? AcharProcessador(string nome)
    {
        string detectado = nome.ToUpperInvariant();
        var palavras = Regex.Split(detectado, @"[^A-Z0-9\-]+").Select(SemF).ToHashSet();
        return Catalogo.Processadores.FirstOrDefault(p =>
        {
            var partes = p.Nome.ToUpperInvariant().Split(' ');
            string familia = partes[0] != "CORE" ? partes[0] : partes[1] == "ULTRA" ? "ULTRA" : "";
            return detectado.Contains(familia) && palavras.Contains(SemF(partes[^1]));
        });

        static string SemF(string modelo) => Regex.Replace(modelo, @"(?<=\dK?)F$", "");
    }

    public static Peca? AcharPlaca(string nome) => Catalogo.Placas.FirstOrDefault(p => Simples(p.Nome) == Simples(nome));

    private static string Simples(string nome)
    {
        string limpo = Regex.Replace(nome.ToUpperInvariant(), @"\((R|TM)\)|\b(NVIDIA|AMD|INTEL|GEFORCE|RADEON|GRAPHICS|SERIES|GPU)\b|\b\d+\s*GB\b", " ");
        return Regex.Replace(limpo, @"\s+", " ").Trim();
    }

    public static Equilibrio Comparar(int processador, int placa, double peso) => (placa * peso / processador) switch
    {
        > 1.5 => Equilibrio.ProcessadorSeguraMuito,
        > 1.15 => Equilibrio.ProcessadorSegura,
        >= 0.8 => Equilibrio.Equilibrado,
        >= 0.5 => Equilibrio.PlacaNoLimite,
        _ => Equilibrio.PlacaMuitoNoLimite,
    };

    public static string Descrever(Equilibrio equilibrio) => equilibrio switch
    {
        Equilibrio.ProcessadorSeguraMuito => "O processador segura muito a placa. Trocar o processador é o que mais ajuda.",
        Equilibrio.ProcessadorSegura => "O processador segura um pouco a placa.",
        Equilibrio.Equilibrado => "Equilibrado: nenhum dos dois sobra muito.",
        Equilibrio.PlacaNoLimite => "A placa de vídeo é o limite, o que é normal em jogos. Para mais FPS, troque a placa.",
        _ => "A placa de vídeo é o limite e o processador sobra. Uma placa melhor rende bem mais.",
    };

    public static string SobreRam(int gb) => gb switch
    {
        < 12 => $"{gb} GB de RAM é pouco para jogos atuais. 16 GB é o recomendado.",
        < 24 => $"{gb} GB de RAM atende a maioria dos jogos.",
        _ => $"{gb} GB de RAM sobra para jogar.",
    };

    public static string SobreVram(int gb) => gb switch
    {
        < 8 => $"{gb} GB de memória de vídeo é pouco para jogos atuais: baixe as texturas.",
        < 12 => $"{gb} GB de memória de vídeo dá em 1080p; em 1440p e 4K pode faltar com texturas no máximo.",
        _ => $"{gb} GB de memória de vídeo dá folga.",
    };
}

using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Folga.Core;

public sealed record Peca(string Nome, int Indice, int Vram = 0, int Single = 0, int Multi = 0, double Tflops = 0, int G3d = 0)
{
    public override string ToString() => Nome;

    public string Notas => Tflops > 0
        ? $"{Tflops:0.#} TFLOPS" + (G3d > 0 ? $" · PassMark G3D {G3d:N0}" : "") + (Vram > 0 ? $" · {Vram} GB" : "")
        : (Single > 0 ? $"1 núcleo {Single:N0}" : "") + (Multi > 0 ? $" · todos os núcleos {Multi:N0}" : "");
}

public sealed record Catalogo(string Atualizado, IReadOnlyList<Peca> Processadores, IReadOnlyList<Peca> Placas, string Fontes = "");

public enum Equilibrio { ProcessadorSeguraMuito, ProcessadorSegura, Equilibrado, PlacaNoLimite, PlacaMuitoNoLimite }

public static class Calculadora
{
    public static readonly (string Nome, int Altura, double Peso)[] Resolucoes =
        [("1920×1080", 1080, 1.0), ("2560×1440", 1440, 0.72), ("3840×2160", 2160, 0.43)];

    private static Catalogo? _catalogo;

    public static Catalogo Catalogo => _catalogo ??= Ler();

    private static readonly JsonSerializerOptions Opcoes = new() { PropertyNameCaseInsensitive = true };

    /// <summary>O catálogo que veio dentro do app: vale sem internet e enquanto o servidor não publicar um.</summary>
    private static Catalogo Ler()
    {
        using var arquivo = typeof(Calculadora).Assembly.GetManifestResourceStream("pecas.json")!;
        return JsonSerializer.Deserialize<Catalogo>(arquivo, Opcoes)!;
    }

    /// <summary>A cópia do último catálogo baixado do servidor.</summary>
    public static string Cache => Path.Combine(Config.Pasta, "pecas.json");

    public static void CarregarDoCache(string? arquivo = null)
    {
        try
        {
            if (File.Exists(arquivo ?? Cache)) Usar(File.ReadAllText(arquivo ?? Cache));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    /// <returns>false quando o catálogo está incompleto ou é mais velho que o do app (depois de uma atualização, vale o do app)</returns>
    public static bool Usar(string json)
    {
        Catalogo? novo;
        try { novo = JsonSerializer.Deserialize<Catalogo>(json, Opcoes); }
        catch (JsonException) { return false; }
        // AcharProcessador conta com a família antes do modelo ("Ryzen 5 5600").
        if (novo is not { Processadores.Count: > 0, Placas.Count: > 0 } ||
            !novo.Processadores.All(p => p is { Indice: > 0, Nome: not null } && p.Nome.Contains(' ')) ||
            !novo.Placas.All(p => p is { Indice: > 0, Nome.Length: > 0 }) || Mes(novo) < Mes(Ler()))
            return false;
        _catalogo = novo;
        return true;

        static DateTime Mes(Catalogo c) =>
            DateTime.TryParseExact(c.Atualizado, "MM/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var mes) ? mes : default;
    }

    public static void Guardar(string json, string? arquivo = null)
    {
        string destino = arquivo ?? Cache;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(destino)!);
            if (Config.PodeGravar(destino)) File.WriteAllText(destino, json);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    public static Peca? AcharProcessador(string nome)
    {
        string detectado = nome.ToUpperInvariant();
        var palavras = Regex.Split(detectado, @"[^A-Z0-9\-]+").Select(SemF).ToHashSet();
        return Catalogo.Processadores.FirstOrDefault(p =>
        {
            var partes = p.Nome.ToUpperInvariant().Split(' ');
            string familia = partes[0] != "CORE" ? partes[0] : partes[1] == "ULTRA" ? "ULTRA" : "";
            bool plus = partes[^1] == "PLUS";
            return detectado.Contains(familia) && palavras.Contains(SemF(plus ? partes[^2] : partes[^1])) && palavras.Contains("PLUS") == plus;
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

    public const double Maximo = 1.15, Minimo = 0.8;

    public static double Aproveitamento(int processador, int placa, double peso) => Math.Min(1.0, processador / (placa * peso));

    public static IReadOnlyList<Peca> PlacasParaProcessador(Peca processador, double peso, int quantas = 5) =>
        Catalogo.Placas.Where(p => p.Indice * peso / processador.Indice is >= Minimo and <= Maximo)
            .OrderByDescending(p => p.Indice).Take(quantas).ToList();

    public static IReadOnlyList<Peca> ProcessadoresParaPlaca(Peca placa, double peso, int quantas = 5) =>
        Catalogo.Processadores.Where(p => placa.Indice * peso / p.Indice is >= Minimo and <= Maximo)
            .OrderBy(p => p.Indice).Take(quantas).ToList();

    public static string PedidoParaIa(Peca processador, Peca placa, int ramGb, int vramGb, int altura, double peso)
    {
        string Lista(IEnumerable<Peca> pecas) => string.Join("; ", pecas.Select(p => $"{p.Nome} (índice {p.Indice}, {p.Notas})"));
        string estado = Descrever(Comparar(processador.Indice, placa.Indice, peso));
        return $"""
            ## Peças comparadas (tabela do Folga de {Catalogo.Atualizado}; índice de jogos é estimativa, notas são do PassMark)
            - Processador: {processador.Nome}: índice de jogos {processador.Indice}, {processador.Notas}
            - Placa de vídeo: {placa.Nome}: índice de jogos {placa.Indice}, {placa.Notas}, {(vramGb > 0 ? vramGb : placa.Vram)} GB de memória de vídeo
            - RAM: {ramGb} GB. Tela: {altura}p
            - Leitura do Folga: {estado} A placa rende {Aproveitamento(processador.Indice, placa.Indice, peso):P0} do que poderia com este processador.
            - Placas que combinam com o processador em {altura}p: {Lista(PlacasParaProcessador(processador, peso))}
            - Processadores que combinam com a placa em {altura}p: {Lista(ProcessadoresParaPlaca(placa, peso))}
            """;
    }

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

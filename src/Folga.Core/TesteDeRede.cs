using System.Text.Json;

namespace Folga.Core;

public sealed record ResultadoDeRede(DateTime Quando, double Desce, double Sobe, double Ping);

public sealed class HistoricoDeRede(string? arquivo = null)
{
    private const int Guardados = 100;

    public static readonly (int Minutos, string Nome)[] Intervalos =
        [(0, "Desligado"), (30, "A cada 30 minutos"), (60, "A cada hora"), (180, "A cada 3 horas")];

    public string Arquivo { get; } = arquivo ?? Path.Combine(Config.Pasta, "rede.jsonl");

    public List<ResultadoDeRede> Ler()
    {
        try { return File.Exists(Arquivo) ? File.ReadLines(Arquivo).Select(Interpretar).OfType<ResultadoDeRede>().ToList() : []; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return []; }
    }

    public void Anotar(ResultadoDeRede resultado)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Arquivo)!);
            if (!Config.PodeGravar(Arquivo)) return;
            var linhas = Ler().Append(resultado).TakeLast(Guardados).Select(r => JsonSerializer.Serialize(r));
            File.WriteAllLines(Arquivo, linhas.ToList());
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    private static ResultadoDeRede? Interpretar(string linha)
    {
        try { return JsonSerializer.Deserialize<ResultadoDeRede>(linha) is { Quando.Year: > 2000 } r ? r : null; }
        catch (JsonException) { return null; }
    }

    public static bool HoraDeTestar(DateTime? ultimo, DateTime agora, int minutos) =>
        minutos > 0 && (ultimo == null || agora - ultimo >= TimeSpan.FromMinutes(minutos));

    public static string Ha(DateTime quando, DateTime agora)
    {
        var passou = agora - quando;
        return passou.TotalMinutes < 1 ? "agora"
            : passou.TotalHours < 1 ? $"há {(int)passou.TotalMinutes} min"
            : passou.TotalDays < 1 ? $"há {(int)passou.TotalHours} h"
            : $"há {(int)passou.TotalDays} d";
    }

    public static async Task<ResultadoDeRede?> Medir(Action<string>? andamento = null)
    {
        andamento?.Invoke("Medindo download…");
        double desce = await Velocidade.Medir(upload: false);
        andamento?.Invoke("Medindo upload…");
        double sobe = await Velocidade.Medir(upload: true);
        if (desce == 0 && sobe == 0) return null;
        andamento?.Invoke("Medindo o ping…");
        var ping = await Jogos.TestarRede();
        return new ResultadoDeRede(DateTime.Now, Math.Round(desce, 1), Math.Round(sobe, 1), Math.Round(ping.MediaMs));
    }
}

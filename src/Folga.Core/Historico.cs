using System.Text.Json;

namespace Folga.Core;

/// <summary>Uma linha do historico.jsonl. Os nomes dos campos são o formato gravado nos computadores.</summary>
public sealed record RegistroHistorico(DateTime Quando, string Regra, string Nome, string Status, long Bytes, int Apagados, int Mantidos, int Falhas);

public static class Historico
{
    public static string Arquivo => Path.Combine(Config.Pasta, "historico.jsonl");

    public static void Anotar(Limpado l, string? arquivo = null)
    {
        string destino = arquivo ?? Arquivo;
        var registro = new RegistroHistorico(DateTime.Now, l.Regra.Id, l.Regra.Nome, l.Status.ToString(),
                                             l.Bytes, l.Apagados, l.Mantidos, l.Falhas);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(destino)!);
            if (Config.PodeGravar(destino))
                File.AppendAllText(destino, JsonSerializer.Serialize(registro) + Environment.NewLine);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    /// <summary>Os registros mais novos primeiro. Linha estragada é ignorada.</summary>
    public static List<RegistroHistorico> Ler(int maximo = 100, string? arquivo = null)
    {
        string origem = arquivo ?? Arquivo;
        if (!File.Exists(origem)) return [];
        return File.ReadLines(origem).Reverse().Select(Interpretar).OfType<RegistroHistorico>().Take(maximo).ToList();
    }

    private static RegistroHistorico? Interpretar(string linha)
    {
        try
        {
            var r = JsonSerializer.Deserialize<RegistroHistorico>(linha);
            return r is { Regra: not null, Nome: not null } ? r : null;
        }
        catch (JsonException) { return null; }
    }
}

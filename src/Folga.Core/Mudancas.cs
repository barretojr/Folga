namespace Folga.Core;

/// <param name="Aba">onde se desfaz</param>
public sealed record Mudanca(string Titulo, string Detalhe, string Aba);

/// <summary>O que o Folga mudou e ainda dá para desfazer, pelas cópias dos valores originais que ele guardou.</summary>
public static class Mudancas
{
    public static List<Mudanca> Listar(string? pasta = null)
    {
        pasta ??= Config.Pasta;
        var lista = new List<Mudanca>();
        try
        {
            var ajustes = new Otimizador(Path.Combine(pasta, "otimizacoes.json")).Guardadas();
            if (ajustes.Count > 0) lista.Add(new($"{ajustes.Count} ajuste(s) do Windows", string.Join(" · ", ajustes.Select(o => o.Titulo)), "Otimizar"));
            if (File.Exists(Path.Combine(pasta, "dns.json"))) lista.Add(new("DNS trocado", "Rede", "Rede"));
            if (new AjustesDaPlaca(arquivo: Path.Combine(pasta, "placa.json")).PodeDesfazer) lista.Add(new("Ajustes da placa de rede", "Rede", "Rede"));
            string jogos = Path.Combine(pasta, "jogos");
            int quantos = Directory.Exists(jogos) ? Directory.GetFiles(jogos, "*.json").Length : 0;
            if (quantos > 0) lista.Add(new($"Opções gráficas de {quantos} jogo(s)", "Jogos", "Jogos"));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Text.Json.JsonException) { }
        return lista;
    }
}

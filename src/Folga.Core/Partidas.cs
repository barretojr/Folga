using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Folga.Core;

public sealed record Partida(
    DateTime Inicio, string Jogo, int Segundos, double FpsMedio, double FpsPior1,
    double? Cpu, double? Gpu, double Ram, double? CpuTemp, double? GpuTemp,
    string[] Conclusoes, string[] Sugestoes, string Arquivo, double PiorQuadroMs = 0, int Engasgos = 0);

public sealed class Partidas(string? pasta = null)
{
    public string Pasta { get; } = pasta ?? Path.Combine(Config.Pasta, "partidas");

    private string Indice => Path.Combine(Pasta, "partidas.jsonl");

    public static string[] Sugerir(Diagnostico diagnostico, int hertz)
    {
        bool encheOMonitor = hertz > 0 && diagnostico.FpsTipico >= hertz * 0.9;
        return diagnostico.Conclusoes.Select(c => c.Limite switch
        {
            Limite.TemperaturaDoProcessador => "Antes de mexer nos gráficos, limpe o cooler e confira a pasta térmica.",
            Limite.TemperaturaDaPlaca => "Melhore a ventilação do gabinete. Limitar o FPS também reduz o calor.",
            Limite.Memoria => "Marque o que pode fechar no grupo e ligue o Modo jogo na aba Jogos.",
            Limite.MemoriaDeVideo => "Baixe a qualidade das texturas.",
            Limite.LimiteDeFps => encheOMonitor ? "O jogo já acompanha o monitor: não há o que mudar."
                : $"O monitor aceita {hertz} Hz: desligue o VSync ou suba o limite de quadros.",
            Limite.PlacaDeVideo => encheOMonitor ? "O jogo já acompanha o monitor: dá para subir a qualidade."
                : "Na aba Jogos, mova o controle um passo para Desempenho, ou baixe a resolução.",
            Limite.Processador => "Reduza distância de visão e multidões. Na aba Jogos, teste Prioridade alta e compare duas gravações.",
            Limite.Equilibrado or Limite.Indefinido => "Mude uma opção de cada vez e compare duas gravações.",
            _ => "",
        }).Where(s => s.Length > 0).Distinct().ToArray();
    }

    public static Partida Resumir(IReadOnlyList<Amostra> amostras, Diagnostico diagnostico, DateTime inicio, int hertz, string arquivo)
    {
        double? Media(Func<Amostra, float?> valor) =>
            amostras.Select(valor).OfType<float>().Select(v => (double)v).ToList() is { Count: > 0 } lista ? Math.Round(lista.Average(), 1) : null;
        var fps = amostras.Select(a => a.Fps).Order().ToArray();

        return new Partida(
            inicio, diagnostico.Jogo, amostras.Count, Math.Round(fps.Average(), 1), Math.Round(fps[(fps.Length - 1) / 100], 1),
            Media(a => a.CpuUso), Media(a => a.GpuUso), Math.Round(amostras.Average(a => a.Ram) * 100, 1),
            Media(a => a.CpuTemp), Media(a => a.GpuTemp),
            diagnostico.Conclusoes.Select(c => c.Titulo).ToArray(), Sugerir(diagnostico, hertz), arquivo,
            Math.Round(amostras.Max(a => a.PiorQuadroMs), 1), amostras.Sum(a => a.Engasgos));
    }

    public static string Csv(IReadOnlyList<Amostra> amostras)
    {
        var texto = new StringBuilder("segundo,fps,cpu_uso,cpu_nucleo,cpu_temp,cpu_mhz,gpu_uso,gpu_temp,gpu_mhz,ram,vram,pior_quadro_ms,engasgos\n");
        for (int i = 0; i < amostras.Count; i++)
        {
            var a = amostras[i];
            double?[] valores = [i + 1, a.Fps, a.CpuUso, a.CpuNucleo, a.CpuTemp, a.CpuMhz, a.GpuUso, a.GpuTemp, a.GpuMhz, a.Ram, a.Vram, a.PiorQuadroMs, a.Engasgos];
            texto.AppendJoin(',', valores.Select(v => v?.ToString("0.##", CultureInfo.InvariantCulture) ?? "")).Append('\n');
        }
        return texto.ToString();
    }

    /// <summary>O que mudou em relação à gravação anterior do mesmo jogo. Vazio quando não há anterior.</summary>
    public static string Comparar(Partida atual, IEnumerable<Partida> todas)
    {
        if (todas.Where(p => p.Jogo == atual.Jogo && p.Inicio < atual.Inicio).MaxBy(p => p.Inicio) is not { } antes) return "";
        static string Mudou(double de, double para) => $"{de:0} → {para:0}";
        // Gravação antiga não media engasgos: zero nela não quer dizer que não houve.
        string travadas = antes.PiorQuadroMs > 0 && atual.PiorQuadroMs > 0
            ? $" · engasgos por minuto {Mudou(PorMinuto(antes), PorMinuto(atual))}" : "";
        return $"Desde {antes.Inicio:dd/MM HH:mm}: FPS {Mudou(antes.FpsMedio, atual.FpsMedio)} · pior 1% {Mudou(antes.FpsPior1, atual.FpsPior1)}{travadas}";

        static double PorMinuto(Partida p) => p.Segundos > 0 ? p.Engasgos * 60.0 / p.Segundos : 0;
    }

    public Partida? Guardar(IReadOnlyList<Amostra> amostras, Diagnostico diagnostico, DateTime inicio, int hertz)
    {
        try
        {
            Directory.CreateDirectory(Pasta);
            string nome = inicio.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + ".csv";
            if (!Config.PodeGravar(Indice) || !Config.PodeGravar(Path.Combine(Pasta, nome))) return null;
            var partida = Resumir(amostras, diagnostico, inicio, hertz, nome);
            File.WriteAllText(Path.Combine(Pasta, nome), Csv(amostras));
            File.AppendAllText(Indice, JsonSerializer.Serialize(partida) + Environment.NewLine);
            return partida;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
    }

    public List<Partida> Ler()
    {
        try { return File.Exists(Indice) ? File.ReadLines(Indice).Select(Interpretar).OfType<Partida>().Reverse().ToList() : []; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return []; }
    }

    private static Partida? Interpretar(string linha)
    {
        try { return JsonSerializer.Deserialize<Partida>(linha) is { Jogo: not null, Arquivo: not null, Conclusoes: not null, Sugestoes: not null } p ? p : null; }
        catch (JsonException) { return null; }
    }

    public string CaminhoDe(Partida partida) => Path.Combine(Pasta, Path.GetFileName(partida.Arquivo));

    public void Apagar(Partida partida)
    {
        try
        {
            var restantes = Ler().Where(p => p.Arquivo != partida.Arquivo).Reverse().Select(p => JsonSerializer.Serialize(p)).ToList();
            if (!Config.PodeGravar(Indice)) return;
            File.WriteAllLines(Indice, restantes);
            if (partida.Arquivo.EndsWith(".csv", StringComparison.OrdinalIgnoreCase)) File.Delete(CaminhoDe(partida));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}

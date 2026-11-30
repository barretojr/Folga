using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Folga.Core;

public sealed record PecasDoPc(
    string Processador, string Placa, int VramGb, int RamGb, int TelaLargura, int TelaAltura, int Hertz, string Driver);

public sealed record SessaoDeFps(
    DateTime Inicio, string Jogo, string Loja, int Segundos, double FpsMedio, double Baixo1, PecasDoPc Pc, string Folga);

public sealed record FpsDoJogo(string Jogo, double FpsMedio, double Baixo1, int Partidas, int Segundos);

public sealed class ColetaDeFps(Jogo jogo)
{
    public const int MinimoDeSegundos = 60;

    private readonly List<double> _fps = [], _baixos = [];

    public Jogo Jogo { get; } = jogo;
    public DateTime Inicio { get; } = DateTime.Now;
    public int Segundos => _fps.Count;

    public void Adicionar(double fps, double baixo1)
    {
        if (fps < 10) return;
        _fps.Add(fps);
        _baixos.Add(baixo1);
    }

    public SessaoDeFps? Fechar(PecasDoPc pc, string versao) =>
        Segundos < MinimoDeSegundos ? null
        : new SessaoDeFps(Inicio, Jogo.Nome, Jogo.Loja, Segundos, Math.Round(_fps.Average(), 1),
                          Math.Round(_baixos.Order().ElementAt(_baixos.Count / 2), 1), pc, versao);
}

public static partial class HistoricoDeFps
{
    public static string Arquivo => Path.Combine(Config.Pasta, "fps.jsonl");

    public static Jogo? AcharJogo(string processo, string? caminho, Biblioteca biblioteca, Func<Jogo, IEnumerable<string>> executaveis)
    {
        if (NaoEOJogo().IsMatch(processo)) return null;
        return caminho != null
            ? biblioteca.Jogos.FirstOrDefault(j => Protecao.Dentro(caminho, j.Pasta))
            : biblioteca.Jogos.FirstOrDefault(j => executaveis(j).Contains(processo, StringComparer.OrdinalIgnoreCase));
    }

    [GeneratedRegex("client|launcher|crash|setup|install", RegexOptions.IgnoreCase)]
    private static partial Regex NaoEOJogo();

    public static int ProcessoNaFrente()
    {
        GetWindowThreadProcessId(GetForegroundWindow(), out int processo);
        return processo;
    }

    public static void Anotar(SessaoDeFps sessao, string? arquivo = null)
    {
        string destino = arquivo ?? Arquivo;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(destino)!);
            if (Config.PodeGravar(destino)) File.AppendAllText(destino, JsonSerializer.Serialize(sessao) + Environment.NewLine);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    public static List<SessaoDeFps> Ler(string? arquivo = null)
    {
        string origem = arquivo ?? Arquivo;
        try { return File.Exists(origem) ? File.ReadLines(origem).Select(Interpretar).OfType<SessaoDeFps>().ToList() : []; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return []; }
    }

    private static SessaoDeFps? Interpretar(string linha)
    {
        try { return JsonSerializer.Deserialize<SessaoDeFps>(linha) is { Jogo: not null, Segundos: > 0 } s ? s : null; }
        catch (JsonException) { return null; }
    }

    public static void Apagar(string? arquivo = null)
    {
        try { File.Delete(arquivo ?? Arquivo); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    public static FpsDoJogo? Resumir(IEnumerable<SessaoDeFps> sessoes, string jogo)
    {
        var dele = sessoes.Where(s => s.Jogo == jogo).ToList();
        int segundos = dele.Sum(s => s.Segundos);
        return segundos == 0 ? null
            : new FpsDoJogo(jogo, dele.Sum(s => s.FpsMedio * s.Segundos) / segundos, dele.Sum(s => s.Baixo1 * s.Segundos) / segundos,
                            dele.Count, segundos);
    }

    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr janela, out int processo);
}

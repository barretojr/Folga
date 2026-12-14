namespace Folga.Core;

public sealed record Amostra(
    string Jogo, double Fps, float? CpuUso, float? CpuNucleo, float? CpuTemp, float? CpuMhz,
    float? GpuUso, float? GpuTemp, float? GpuMhz, double Ram, double? Vram, double PiorQuadroMs = 0, int Engasgos = 0);

public enum Limite
{
    TemperaturaDoProcessador, TemperaturaDaPlaca, Memoria, MemoriaDeVideo,
    LimiteDeFps, PlacaDeVideo, Processador, Equilibrado, Indefinido, SemDados,
}

public sealed record Conclusao(Limite Limite, string Titulo, string Detalhe);

public sealed record Diagnostico(string Jogo, int Segundos, double FpsTipico, IReadOnlyList<Conclusao> Conclusoes);

public sealed class Medicao
{
    private readonly Dictionary<string, List<Amostra>> _porJogo = new(StringComparer.OrdinalIgnoreCase);

    public void Adicionar(Amostra amostra)
    {
        if (!_porJogo.TryGetValue(amostra.Jogo, out var lista)) _porJogo[amostra.Jogo] = lista = [];
        lista.Add(amostra);
    }

    public IReadOnlyList<Amostra> Principais => _porJogo.Values.MaxBy(l => l.Count) ?? [];
}

public static class Gargalo
{
    public const int MinimoDeSegundos = 60;
    public const int SegundosIdeais = 180;

    public static Amostra Amostrar(Fps fps, Resumo resumo, IReadOnlyList<Leitura> tudo, double ram)
    {
        var nucleos = tudo.Where(l => l.Tipo == "Load" && l.Nome.StartsWith("CPU Core", StringComparison.Ordinal)).ToList();
        var placa = tudo.Where(l => l.Tipo == "Load" && l.Nome == "GPU Core").MaxBy(l => l.Valor);
        float? DaPlaca(string tipo, string nome) =>
            placa == null ? null : tudo.FirstOrDefault(l => l.Hardware == placa.Hardware && l.Tipo == tipo && l.Nome == nome)?.Valor;
        float? usada = DaPlaca("SmallData", "GPU Memory Used"), total = DaPlaca("SmallData", "GPU Memory Total");

        var (pior, engasgos) = ContaDeQuadros.Tropecos(fps.Tempos);

        return new Amostra(
            fps.Processo, fps.Atual, resumo.CpuUso, nucleos.Count > 0 ? nucleos.Max(l => l.Valor) : null,
            resumo.CpuTemp, resumo.CpuMhz,
            placa?.Valor ?? resumo.GpuUso, DaPlaca("Temperature", "GPU Core") ?? resumo.GpuTemp,
            DaPlaca("Clock", "GPU Core") ?? resumo.GpuMhz,
            ram, usada is { } u && total is > 0 ? u / total.Value : null, pior, engasgos);
    }

    public static Diagnostico? Avaliar(IReadOnlyList<Amostra> amostras, int hertz)
    {
        if (amostras.Count < MinimoDeSegundos) return null;
        double tipico = Percentil(amostras.Select(a => a.Fps), 0.5);
        var conclusoes = new List<Conclusao>();

        if (Esquentou(amostras, a => a.CpuTemp, a => a.CpuMhz, quente: 92, extremo: 97))
            conclusoes.Add(new(Limite.TemperaturaDoProcessador, "O processador está esquentando demais",
                $"Chegou a {amostras.Max(a => a.CpuTemp):0} °C. Quente assim ele reduz o clock para se proteger. Confira o cooler, a pasta térmica e a ventilação do gabinete."));

        if (Esquentou(amostras, a => a.GpuTemp, a => a.GpuMhz, quente: 83, extremo: 90))
            conclusoes.Add(new(Limite.TemperaturaDaPlaca, "A placa de vídeo está esquentando demais",
                $"Chegou a {amostras.Max(a => a.GpuTemp):0} °C. Quente assim ela reduz o clock para se proteger. Limpe o pó e melhore a ventilação."));

        if (Parte(amostras, a => a.Ram >= 0.9) >= 0.5)
            conclusoes.Add(new(Limite.Memoria, "A memória RAM está no limite",
                $"Ficou acima de 90% em {Parte(amostras, a => a.Ram >= 0.9):P0} do tempo. Feche programas antes de jogar; se continuar, mais RAM ajuda."));

        if (Parte(amostras, a => a.Vram >= 0.95) >= 0.3)
            conclusoes.Add(new(Limite.MemoriaDeVideo, "A memória de vídeo está quase cheia",
                "Baixar a qualidade das texturas ou a resolução costuma acabar com os engasgos."));

        conclusoes.Add(QuemSegura(amostras, tipico, hertz));
        return new Diagnostico(amostras[0].Jogo, amostras.Count, tipico, conclusoes);
    }

    private static Conclusao QuemSegura(IReadOnlyList<Amostra> amostras, double tipico, int hertz)
    {
        if (amostras.Count(a => a.GpuUso != null) < amostras.Count / 2)
            return new(Limite.SemDados, "Não deu para ler o uso da placa de vídeo",
                "Sem esse número não há como comparar a placa com o processador.");

        double cheia = Parte(amostras, a => a.GpuUso >= 95);
        if (cheia >= 0.6)
            return new(Limite.PlacaDeVideo, "A placa de vídeo é o limite",
                $"Ficou acima de 95% em {cheia:P0} do tempo. É o normal em jogo pesado. Para mais FPS, baixe a resolução ou os gráficos.");

        bool folga = Parte(amostras, a => a.GpuUso < 85) >= 0.6;
        bool estavel = Parte(amostras, a => Math.Abs(a.Fps - tipico) <= tipico * 0.03) >= 0.7;
        double[] tetos = [30, 60, 90, 120, 144, 165, 240, hertz, hertz / 2.0];
        if (estavel && Parte(amostras, a => a.GpuUso < 90) >= 0.6 && tetos.Any(t => t > 0 && Math.Abs(tipico - t) <= t * 0.03))
            return new(Limite.LimiteDeFps, "O FPS está travado por um limite",
                $"Ficou parado perto de {tipico:0} FPS com a placa de vídeo sobrando. Se quiser mais, desligue o VSync ou o limitador de quadros do jogo.");

        double ocupado = Parte(amostras, a => a.CpuNucleo >= 90 || a.CpuUso >= 85);
        if (folga && ocupado >= 0.5)
            return new(Limite.Processador, "O processador é o limite",
                $"A placa de vídeo sobrou enquanto o processador tinha um núcleo cheio em {ocupado:P0} do tempo. Baixar a resolução não ajuda; reduza distância de visão, sombras e quantidade de pessoas na tela.");

        if (folga)
            return new(Limite.Indefinido, "A placa de vídeo está sobrando, sem culpado claro",
                "Pode ser o processador (o Windows reveza o trabalho entre os núcleos e esconde o núcleo cheio) ou um limite do próprio jogo.");

        return new(Limite.Equilibrado, "Nada se destacou",
            "A placa de vídeo trabalhou bastante, sem ficar no talo o tempo todo.");
    }

    private static bool Esquentou(IReadOnlyList<Amostra> amostras, Func<Amostra, float?> temperatura, Func<Amostra, float?> clock,
                                  int quente, int extremo)
    {
        double normal = Percentil(amostras.Select(clock).OfType<float>().Select(v => (double)v), 0.95);
        return Parte(amostras, a => temperatura(a) >= quente && clock(a) <= normal * 0.9) >= 0.1
               || Parte(amostras, a => temperatura(a) >= extremo) >= 0.3;
    }

    private static double Parte(IReadOnlyList<Amostra> amostras, Func<Amostra, bool> vale) =>
        (double)amostras.Count(vale) / amostras.Count;

    private static double Percentil(IEnumerable<double> valores, double qual)
    {
        var emOrdem = valores.Order().ToArray();
        return emOrdem.Length == 0 ? 0 : emOrdem[(int)((emOrdem.Length - 1) * qual)];
    }
}

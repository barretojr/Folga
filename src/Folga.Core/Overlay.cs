namespace Folga.Core;

public sealed record ItemDoOverlay(string Id, string Grupo, string Nome);

public static class Overlay
{
    public static readonly ItemDoOverlay[] Itens =
    [
        new("fps", "Quadros", "FPS agora"),
        new("media", "Quadros", "FPS médio"),
        new("baixo1", "Quadros", "1% low"),
        new("minimo", "Quadros", "FPS mínimo"),
        new("maximo", "Quadros", "FPS máximo"),
        new("quadro", "Quadros", "Tempo de quadro"),
        new("grafico", "Quadros", "Gráfico"),
        new("cpu", "Processador", "Uso da CPU"),
        new("cpu-temp", "Processador", "Temperatura da CPU"),
        new("cpu-watts", "Processador", "Consumo da CPU"),
        new("cpu-mhz", "Processador", "Clock da CPU"),
        new("gpu", "Placa de vídeo", "Uso da GPU"),
        new("gpu-temp", "Placa de vídeo", "Temperatura da GPU"),
        new("gpu-watts", "Placa de vídeo", "Consumo da GPU"),
        new("gpu-mhz", "Placa de vídeo", "Clock da GPU"),
        new("vram", "Placa de vídeo", "VRAM"),
        new("ram", "Memória e outros", "RAM"),
        new("fan", "Memória e outros", "Ventoinha"),
        new("rede", "Memória e outros", "Rede"),
        new("tempo", "Memória e outros", "Tempo de jogo"),
        new("relogio", "Memória e outros", "Relógio"),
    ];

    public static List<string> Padrao() => ["fps", "media", "baixo1", "grafico", "cpu", "cpu-temp", "gpu", "gpu-temp", "ram", "vram"];

    public static List<string> Migrar(IReadOnlyList<string> antigos)
    {
        if (!antigos.Any(i => i is "detalhe" or "uso" or "temperatura")) return [.. antigos];
        var novos = new List<string> { "fps" };
        foreach (var item in antigos)
            novos.AddRange(item switch
            {
                "detalhe" => ["baixo1", "quadro", "tempo"],
                "uso" => ["cpu", "gpu", "ram"],
                "temperatura" => ["cpu-temp", "gpu-temp"],
                _ => (string[])[item],
            });
        return novos.Distinct().ToList();
    }
}

public sealed class ContaDaSessao
{
    private string _processo = "";
    private double _soma;
    private int _leituras;
    private DateTime _inicio;

    public double Media => _leituras == 0 ? 0 : _soma / _leituras;
    public double Minimo { get; private set; }
    public double Maximo { get; private set; }
    public TimeSpan Duracao { get; private set; }

    public void Adicionar(string processo, double fps, DateTime agora)
    {
        if (processo != _processo)
            (_processo, _soma, _leituras, _inicio, Minimo, Maximo) = (processo, 0, 0, agora, double.MaxValue, 0);
        _soma += fps;
        _leituras++;
        (Minimo, Maximo, Duracao) = (Math.Min(Minimo, fps), Math.Max(Maximo, fps), agora - _inicio);
    }
}

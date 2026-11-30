namespace Folga.Core;

public sealed class BlocoDoPainel
{
    public string Medida { get; set; } = "cpu";
    public string Estilo { get; set; } = "Anel";
    public string Cor { get; set; } = "Verde";
    public bool Largo { get; set; }
}

public sealed record EstadoDoPc(Resumo Sensores, Memoria Memoria, double? Fps);

public sealed record Medidor(string Id, string Nome, string Unidade, Func<EstadoDoPc, double?> Valor, Func<EstadoDoPc, double?, double> Teto);

public static class Painel
{
    public static readonly string[] Estilos = ["Anel", "Gráfico", "Número"];

    public static readonly Medidor[] Medidores =
    [
        new("cpu", "Uso do processador", "%", e => e.Sensores.CpuUso, (_, _) => 100),
        new("cpu-temp", "Temperatura do processador", "°C", e => e.Sensores.CpuTemp, (_, _) => 100),
        new("cpu-clock", "Clock do processador", "MHz", e => e.Sensores.CpuMhz, (_, v) => Math.Max(5000, v ?? 0)),
        new("cpu-watts", "Consumo do processador", "W", e => e.Sensores.CpuWatts, (_, v) => Math.Max(150, v ?? 0)),
        new("gpu", "Uso da placa de vídeo", "%", e => e.Sensores.GpuUso, (_, _) => 100),
        new("gpu-temp", "Temperatura da placa de vídeo", "°C", e => e.Sensores.GpuTemp, (_, _) => 100),
        new("gpu-watts", "Consumo da placa de vídeo", "W", e => e.Sensores.GpuWatts, (_, v) => Math.Max(250, v ?? 0)),
        new("vram", "Memória de vídeo", "GB", e => e.Sensores.VramUsadaMb / 1024.0, (e, v) => Math.Max(v ?? 0, (e.Sensores.VramTotalMb ?? 8192) / 1024.0)),
        new("ram", "Memória RAM", "%", e => e.Memoria.FracaoUso * 100, (_, _) => 100),
        new("fps", "FPS do jogo", "FPS", e => e.Fps, (_, v) => Math.Max(240, v ?? 0)),
        new("disco-temp", "Temperatura do disco", "°C", e => e.Sensores.DiscoTemp, (_, _) => 80),
        new("ventoinha", "Ventoinha", "RPM", e => e.Sensores.FanRpm, (_, v) => Math.Max(3000, v ?? 0)),
        new("desce", "Download", "MB/s", e => e.Sensores.RedeDesce / 1048576.0, (_, v) => Math.Max(10, v ?? 0)),
        new("sobe", "Upload", "MB/s", e => e.Sensores.RedeSobe / 1048576.0, (_, v) => Math.Max(10, v ?? 0)),
    ];

    public static List<BlocoDoPainel> Padrao() =>
    [
        new() { Medida = "cpu" }, new() { Medida = "gpu", Cor = "Azul" }, new() { Medida = "ram", Cor = "Amarelo" },
        new() { Medida = "cpu-temp", Estilo = "Gráfico" }, new() { Medida = "gpu-temp", Estilo = "Gráfico", Cor = "Azul" },
        new() { Medida = "fps", Estilo = "Número" },
    ];

    public static Medidor? Achar(string id) => Medidores.FirstOrDefault(m => m.Id == id);

    public static void Mover<T>(IList<T> lista, int de, int para)
    {
        if (de < 0 || de >= lista.Count || para < 0 || para >= lista.Count || de == para) return;
        var item = lista[de];
        lista.RemoveAt(de);
        lista.Insert(para, item);
    }

    public static string Formatar(Medidor medidor, double valor) =>
        valor.ToString(medidor.Unidade is "GB" or "MB/s" ? "0.0" : "0");
}

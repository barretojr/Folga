namespace Folga.Core;

/// <summary>Como mostrar cada tipo de sensor do LibreHardwareMonitor: nome em português, unidade e barra.</summary>
public static class Medidas
{
    private static readonly (string Tipo, string Nome)[] Tipos =
    [
        ("Temperature", "Temperaturas"), ("Load", "Uso"), ("Clock", "Clock"), ("Power", "Consumo"), ("Fan", "Ventoinhas"),
        ("Control", "Controle das ventoinhas"), ("Voltage", "Tensões"), ("Current", "Corrente"), ("Data", "Dados"),
        ("SmallData", "Memória"), ("Throughput", "Transferência"), ("Level", "Saúde"), ("Factor", "Contadores"),
        ("Timing", "Tempos da memória"),
    ];

    public static string NomeDoTipo(string tipo) => Tipos.FirstOrDefault(t => t.Tipo == tipo).Nome ?? tipo;

    public static int Ordem(string tipo)
    {
        int i = Array.FindIndex(Tipos, t => t.Tipo == tipo);
        return i < 0 ? Tipos.Length : i;
    }

    public static string Formatar(string tipo, float v) => tipo switch
    {
        "Temperature" => $"{v:0} °C",
        "Load" or "Control" or "Level" => $"{v:0} %",
        "Clock" => $"{v:0} MHz",
        "Power" => $"{v:0.#} W",
        "Fan" => $"{v:0} RPM",
        "Voltage" => $"{v:0.00} V",
        "Current" => $"{v:0.#} A",
        "Data" => $"{v:0.#} GB",
        "SmallData" => v >= 1024 ? $"{v / 1024:0.0} GB" : $"{v:0} MB",
        "Throughput" => v >= 1048576 ? $"{v / 1048576:0.0} MB/s" : $"{v / 1024:0} KB/s",
        "Timing" => $"{v:0.##} ns",
        _ => $"{v:0.##}",
    };

    /// <summary>Quanto encher a barra (0 a 1), ou null quando o tipo não tem um teto natural.</summary>
    public static double? Fracao(string tipo, float v) => tipo switch
    {
        "Temperature" or "Load" or "Control" or "Level" => Math.Clamp(v / 100.0, 0, 1),
        _ => null,
    };
}

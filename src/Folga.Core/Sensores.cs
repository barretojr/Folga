using LibreHardwareMonitor.Hardware;

namespace Folga.Core;

public sealed record Leitura(string Hardware, string Nome, string Tipo, float Valor);

/// <summary>Valores principais; null = o PC não informa (temperatura da CPU exige administrador e o driver PawnIO).</summary>
public sealed record Resumo(
    float? CpuTemp, float? CpuUso, float? CpuWatts, float? CpuMhz,
    float? GpuTemp, float? GpuUso, float? GpuWatts, float? GpuMhz,
    float? VramUsadaMb, float? VramTotalMb, float? FanRpm, float? RedeDesce, float? RedeSobe, float? DiscoTemp);

/// <summary>Sensores pela biblioteca do LibreHardwareMonitor. Só são abertos quando alguém pede, para poupar RAM.</summary>
public sealed class Sensores : IDisposable
{
    private readonly object _trava = new();
    private Computer? _pc;
    private DateTime _ultimaLeitura, _ultimoPedido;
    private List<Leitura> _leituras = [];
    private Resumo _resumo = new(null, null, null, null, null, null, null, null, null, null, null, null, null, null);

    public (Resumo Resumo, List<Leitura> Tudo) Ler()
    {
        lock (_trava)
        {
            _ultimoPedido = DateTime.UtcNow;
            if (_pc == null)
            {
                _pc = new Computer
                {
                    IsCpuEnabled = true, IsGpuEnabled = true, IsMemoryEnabled = true, IsMotherboardEnabled = true,
                    IsStorageEnabled = true, IsNetworkEnabled = true, IsControllerEnabled = true,
                };
                _pc.Open();
            }
            if (DateTime.UtcNow - _ultimaLeitura >= TimeSpan.FromMilliseconds(400))
            {
                var brutas = new List<(IHardware H, ISensor S)>();
                foreach (var h in _pc.Hardware) Percorrer(h, h, brutas);
                _leituras = brutas.Where(b => b.S.Value is { } v && float.IsFinite(v))
                                  .Select(b => new Leitura(b.H.Name, b.S.Name, b.S.SensorType.ToString(), b.S.Value!.Value)).ToList();
                _resumo = Resumir(brutas);
                _ultimaLeitura = DateTime.UtcNow;
            }
            return (_resumo, _leituras);
        }
    }

    private static void Percorrer(IHardware raiz, IHardware h, List<(IHardware, ISensor)> saida)
    {
        h.Update();
        foreach (var s in h.Sensors) saida.Add((raiz, s));
        foreach (var sub in h.SubHardware) Percorrer(raiz, sub, saida);
    }

    private static Resumo Resumir(List<(IHardware H, ISensor S)> todas)
    {
        bool Gpu(IHardware h) => h.HardwareType is HardwareType.GpuNvidia or HardwareType.GpuAmd or HardwareType.GpuIntel;
        IEnumerable<ISensor> De(Func<IHardware, bool> hw, SensorType tipo) =>
            todas.Where(t => hw(t.H) && t.S.SensorType == tipo && t.S.Value is { } v && float.IsFinite(v)).Select(t => t.S);
        float? Um(IEnumerable<ISensor> s, params string[] preferidos)
        {
            var lista = s.ToList();
            foreach (var p in preferidos)
                if (lista.FirstOrDefault(x => x.Name.Contains(p, StringComparison.OrdinalIgnoreCase)) is { } achado) return achado.Value;
            return lista.Count > 0 ? lista[0].Value : null;
        }
        bool Cpu(IHardware h) => h.HardwareType == HardwareType.Cpu;

        var rpm = De(_ => true, SensorType.Fan).Select(s => s.Value!.Value).DefaultIfEmpty(0).Max();
        var rede = todas.Where(t => t.H.HardwareType == HardwareType.Network && t.S.SensorType == SensorType.Throughput).Select(t => t.S).ToList();
        float? Soma(string nome) => rede.Count == 0 ? null : rede.Where(s => s.Name.Contains(nome)).Sum(s => s.Value ?? 0);

        return new Resumo(
            Um(De(Cpu, SensorType.Temperature).Where(s => s.Value > 0), "Package", "Tctl", "Tdie"),
            Um(De(Cpu, SensorType.Load), "CPU Total"),
            Um(De(Cpu, SensorType.Power).Where(s => s.Value > 0), "Package"),
            De(Cpu, SensorType.Clock).Where(s => !s.Name.Contains("Bus") && s.Value > 0).Select(s => s.Value).Max(),
            Um(De(Gpu, SensorType.Temperature), "GPU Core"),
            Um(De(Gpu, SensorType.Load), "GPU Core"),
            Um(De(Gpu, SensorType.Power), "GPU Package", "GPU Power"),
            Um(De(Gpu, SensorType.Clock), "GPU Core"),
            Um(De(Gpu, SensorType.SmallData).Where(s => s.Name.Contains("Memory Used")), "GPU Memory Used"),
            Um(De(Gpu, SensorType.SmallData).Where(s => s.Name.Contains("Memory Total")), "GPU Memory Total"),
            rpm > 0 ? rpm : null,
            Soma("Download"), Soma("Upload"),
            // "Warning" e "Critical" são os limites que o SSD informa, não a temperatura de agora.
            De(h => h.HardwareType == HardwareType.Storage, SensorType.Temperature)
                .Where(s => !s.Name.Contains("Warning") && !s.Name.Contains("Critical")).Select(s => s.Value).Max());
    }

    /// <summary>Fecha os sensores se ninguém os pediu há um tempo.</summary>
    public void DescansarSeParado(TimeSpan tempo)
    {
        if (!Monitor.TryEnter(_trava)) return;
        try
        {
            if (_pc == null || DateTime.UtcNow - _ultimoPedido < tempo) return;
            _pc.Close();
            (_pc, _leituras, _ultimaLeitura) = (null, [], default);
        }
        finally { Monitor.Exit(_trava); }
    }

    public void Dispose()
    {
        lock (_trava) { _pc?.Close(); _pc = null; }
    }
}

namespace Folga.Core;

/// <summary>O filtro é feito aqui, no PC: o servidor não fica sabendo quais peças você tem.</summary>
public static class EscolhaDeAviso
{
    public static Aviso? Escolher(IEnumerable<Aviso> avisos, IReadOnlyCollection<string> vistos, string gpu, int ramGb, Func<string, bool> jaLigada) =>
        avisos.FirstOrDefault(a =>
            !vistos.Contains(a.Id) &&
            (string.IsNullOrEmpty(a.GpuContem) || gpu.Contains(a.GpuContem, StringComparison.OrdinalIgnoreCase)) &&
            (a.RamGbMaximo is not { } maximo || ramGb <= maximo) &&
            (string.IsNullOrEmpty(a.Otimizacao) || (Otimizador.Todas.Any(o => o.Id == a.Otimizacao) && !jaLigada(a.Otimizacao))));
}

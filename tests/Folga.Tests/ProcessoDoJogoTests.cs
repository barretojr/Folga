using System.Diagnostics;
using Folga.Core;

namespace Folga.Tests;

public class ProcessoDoJogoTests
{
    private static readonly Nucleo[] SeisComSmt = [.. Enumerable.Range(0, 6).Select(i => new Nucleo(3UL << (i * 2), 0))];

    [Fact]
    public void MontaAMascaraDosNucleos()
    {
        ulong Com(Nucleo[] n, bool zero = false, bool fisicos = false, bool desempenho = false) =>
            ProcessoDoJogo.Mascara(n, new OpcoesDeProcesso { LivrarNucleoZero = zero, SoFisicos = fisicos, SoDesempenho = desempenho });

        Assert.Equal(0xFFFUL, Com(SeisComSmt));
        Assert.Equal(0xFFCUL, Com(SeisComSmt, zero: true));
        Assert.Equal(0x555UL, Com(SeisComSmt, fisicos: true));
        Assert.Equal(0x554UL, Com(SeisComSmt, zero: true, fisicos: true));

        Nucleo[] hibrido = [new(0b11, 1), new(0b1100, 1), new(0b1_0000, 0), new(0b10_0000, 0)];
        Assert.Equal(0b1111UL, Com(hibrido, desempenho: true));
        Assert.Equal(0b0101UL, Com(hibrido, fisicos: true, desempenho: true));

        Assert.Equal(0b11UL, Com([new(0b11, 0)], zero: true));
    }

    [Fact]
    public void PreferenciaDePlacaGuardaOResto()
    {
        Assert.Equal("GpuPreference=2;", ProcessoDoJogo.Preferencia(null, true));
        Assert.Null(ProcessoDoJogo.Preferencia("GpuPreference=2;", false));
        Assert.Equal("VRROptimizeEnable=0;GpuPreference=2;", ProcessoDoJogo.Preferencia("GpuPreference=1;VRROptimizeEnable=0;", true));
        Assert.Equal("VRROptimizeEnable=0;", ProcessoDoJogo.Preferencia("VRROptimizeEnable=0;GpuPreference=2;", false));
    }

    [Fact]
    public void AplicaNumProcessoDeVerdade()
    {
        var nucleos = ProcessoDoJogo.Nucleos();
        Assert.NotEmpty(nucleos);

        using var c = new Caixa();
        string exe = Path.Combine(c.Raiz, "folga-nucleos-" + Guid.NewGuid().ToString("N")[..8] + ".exe");
        File.Copy(Path.Combine(Environment.SystemDirectory, "PING.EXE"), exe);
        using var alvo = Process.Start(new ProcessStartInfo(exe, "-t 127.0.0.1")
        { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true })!;
        try
        {
            var opcoes = new OpcoesDeProcesso { LivrarNucleoZero = true, PrioridadeAlta = true };

            Assert.True(ProcessoDoJogo.Aplicar(alvo, nucleos, opcoes));
            alvo.Refresh();
            Assert.Equal(ProcessPriorityClass.High, alvo.PriorityClass);
            Assert.Equal(ProcessoDoJogo.Mascara(nucleos, opcoes), (ulong)alvo.ProcessorAffinity);
        }
        finally
        {
            if (!alvo.HasExited) alvo.Kill();
            alvo.WaitForExit(5000);
        }
    }
}

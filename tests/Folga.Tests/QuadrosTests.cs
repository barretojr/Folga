using Folga.Core;

namespace Folga.Tests;

public class QuadrosTests
{
    private static double[] Instantes(IEnumerable<double> duracoes)
    {
        var lista = new List<double> { 0 };
        foreach (var d in duracoes) lista.Add(lista[^1] + d);
        return [.. lista];
    }

    [Fact]
    public void ContaOFpsDoUltimoSegundoEOsQuadrosLentos()
    {
        // 5 s a 100 FPS, depois 1 s a 50 FPS: o número mostrado é o do último segundo.
        var m = ContaDeQuadros.Medir(Instantes(Enumerable.Repeat(10.0, 500).Concat(Enumerable.Repeat(20.0, 50))))!.Value;

        Assert.Equal(50, m.Fps, 1);
        Assert.Equal(20, m.QuadroMs, 1);
        Assert.Equal(50, m.Baixo1, 1); // 50 quadros lentos em 550 passam de 1%
        Assert.Equal(550, m.Tempos.Length);
        Assert.Null(ContaDeQuadros.Medir([0, 16]));
    }
}
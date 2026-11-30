using Folga.Core;

namespace Folga.Tests;

public class CalculadoraTests
{
    [Theory]
    [InlineData("AMD Ryzen 5 3600 6-Core Processor              ", "Ryzen 5 3600")]
    [InlineData("AMD Ryzen 7 5800X3D 8-Core Processor", "Ryzen 7 5800X3D")]
    [InlineData("AMD Ryzen 7 7700X 8-Core Processor", "Ryzen 7 7700X")]
    [InlineData("AMD Ryzen 5 7500F 6-Core Processor", "Ryzen 5 7500F")]
    [InlineData("12th Gen Intel(R) Core(TM) i5-12400F", "Core i5-12400")]
    [InlineData("Intel(R) Core(TM) i7-13700KF", "Core i7-13700K")]
    [InlineData("Intel(R) Core(TM) i7-7700K CPU @ 4.20GHz", "Core i7-7700K")]
    [InlineData("Intel(R) Core(TM) Ultra 7 265K", "Core Ultra 7 265K")]
    [InlineData("AMD Ryzen 5 5600H with Radeon Graphics", null)]
    [InlineData("Intel(R) Core(TM) i5-12500H", null)]
    public void ReconheceOProcessadorPeloNomeDoWindows(string windows, string? esperado) =>
        Assert.Equal(esperado, Calculadora.AcharProcessador(windows)?.Nome);

    [Theory]
    [InlineData("NVIDIA GeForce RTX 3060", "RTX 3060")]
    [InlineData("NVIDIA GeForce RTX 3060 Ti", "RTX 3060 Ti")]
    [InlineData("AMD Radeon RX 580 Series", "RX 580")]
    [InlineData("Intel(R) Arc(TM) A750 Graphics", "Arc A750")]
    [InlineData("NVIDIA GeForce RTX 4060 Laptop GPU", null)]
    [InlineData("AMD Radeon(TM) Graphics", null)]
    public void ReconheceAPlacaPeloNomeDoWindows(string windows, string? esperado) =>
        Assert.Equal(esperado, Calculadora.AcharPlaca(windows)?.Nome);

    [Fact]
    public void ResolucaoMaiorPassaOPesoParaAPlaca()
    {
        int processador = Calculadora.AcharProcessador("Ryzen 5 3600")!.Indice, placa = Calculadora.AcharPlaca("RTX 3060")!.Indice;

        Assert.Equal([Equilibrio.Equilibrado, Equilibrio.PlacaNoLimite, Equilibrio.PlacaMuitoNoLimite],
                     Calculadora.Resolucoes.Select(r => Calculadora.Comparar(processador, placa, r.Peso)));
        Assert.Equal(Equilibrio.ProcessadorSeguraMuito, Calculadora.Comparar(processador, 350, 1.0));
        Assert.Equal(Equilibrio.ProcessadorSegura, Calculadora.Comparar(processador, 130, 1.0));
    }

    [Fact]
    public void TabelaSemNomesRepetidosNemValoresVazios()
    {
        var c = Calculadora.Catalogo;
        foreach (var lista in new[] { c.Processadores, c.Placas })
        {
            Assert.Equal(lista.Count, lista.Select(p => p.Nome).Distinct().Count());
            Assert.All(lista, p => Assert.True(p.Indice > 0, p.Nome));
        }
        Assert.All(c.Placas, p => Assert.True(p.Vram > 0, p.Nome));
        Assert.All(c.Processadores, p => Assert.Equal(p.Nome, Calculadora.AcharProcessador(p.Nome)?.Nome));
    }
}

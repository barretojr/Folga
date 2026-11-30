using Folga.Core;

namespace Folga.Tests;

public class MaquinaTests
{
    private const long GB = 1L << 30;

    private static int Nivel(string gpu, int vram, int threads = 12, int ram = 16, int largura = 1920, int altura = 1080) =>
        new Maquina(gpu, vram * GB, threads, ram * GB, largura, altura, 144).Recomendar().Nivel;

    [Theory]
    [InlineData("NVIDIA GeForce GTX 1050 Ti", 4, 1)]
    [InlineData("NVIDIA GeForce GTX 1660 SUPER", 6, 2)]
    [InlineData("NVIDIA GeForce RTX 3060", 12, 3)]
    [InlineData("NVIDIA GeForce RTX 4070 SUPER", 12, 4)]
    [InlineData("AMD Radeon RX 580 Series", 8, 1)]
    [InlineData("AMD Radeon RX 6600", 8, 3)]
    [InlineData("AMD Radeon RX 7800 XT", 16, 4)]
    [InlineData("AMD Radeon RX 9070 XT", 16, 4)]
    [InlineData("AMD Radeon(TM) Graphics", 1, 0)]
    [InlineData("Intel(R) UHD Graphics 630", 0, 0)]
    [InlineData("Intel(R) Arc(TM) A750 Graphics", 8, 2)]
    public void RecomendaPelaPlacaDeQualquerMarca(string gpu, int vram, int esperado) => Assert.Equal(esperado, Nivel(gpu, vram));

    [Fact]
    public void ResolucaoMaiorERestoDoPcFracoBaixamONivel()
    {
        Assert.Equal(2, Nivel("NVIDIA GeForce RTX 3060", 12, largura: 2560, altura: 1440));
        Assert.Equal(1, Nivel("NVIDIA GeForce RTX 4080", 16, threads: 4));
        Assert.Equal(2, Nivel("AMD Radeon RX 7800 XT", 16, ram: 8));

        var limitado = new Maquina("NVIDIA GeForce RTX 4080", 16 * GB, 4, 16 * GB, 1920, 1080, 60).Recomendar();
        Assert.Contains("4 threads", limitado.Limite);
    }

    [Fact]
    public void ComDuasPlacasValeADedicada()
    {
        var escolhida = Maquina.MelhorPlaca([("AMD Radeon(TM) Graphics", 2 * GB), ("AMD Radeon RX 6700 XT", 12 * GB)]);
        Assert.Equal("AMD Radeon RX 6700 XT", escolhida.Nome);
        Assert.Equal("", Maquina.MelhorPlaca([]).Nome);
    }
}

using Folga.Core;

namespace Folga.Tests;

public class GargaloTests
{
    private static readonly Amostra Normal = new("jogo", 100, 40, 60, 60, 4500, 70, 60, 1900, 0.5, 0.5);

    private static Amostra[] Vezes(Func<int, Amostra> cada, int quantas = 120) => [.. Enumerable.Range(0, quantas).Select(cada)];

    private static Limite[] Limites(Amostra[] amostras, int hertz = 144) =>
        [.. Gargalo.Avaliar(amostras, hertz)!.Conclusoes.Select(a => a.Limite)];

    private static Amostra Variando(int i) => Normal with { Fps = 80 + i % 40 };

    [Fact]
    public void PrecisaDeUmMinutoDeJogo()
    {
        Assert.Null(Gargalo.Avaliar(Vezes(_ => Normal, 59), 144));
        Assert.NotNull(Gargalo.Avaliar(Vezes(_ => Normal, 60), 144));
    }

    [Fact]
    public void SeparaPlacaProcessadorELimiteDeFps()
    {
        Assert.Equal([Limite.PlacaDeVideo], Limites(Vezes(i => Variando(i) with { GpuUso = 99 })));
        Assert.Equal([Limite.Processador], Limites(Vezes(i => Variando(i) with { GpuUso = 55, CpuNucleo = 98 })));
        Assert.Equal([Limite.LimiteDeFps], Limites(Vezes(_ => Normal with { Fps = 60, GpuUso = 40 })));
        Assert.Equal([Limite.LimiteDeFps], Limites(Vezes(_ => Normal with { Fps = 141, GpuUso = 60 })));
        Assert.Equal([Limite.Indefinido], Limites(Vezes(i => Variando(i) with { GpuUso = 55 })));
        Assert.Equal([Limite.Equilibrado], Limites(Vezes(i => Variando(i) with { GpuUso = 90 })));
        Assert.Equal([Limite.SemDados], Limites(Vezes(i => Variando(i) with { GpuUso = null })));
    }

    [Fact]
    public void ApontaTemperaturaSoQuandoOClockCaiOuEExtrema()
    {
        Assert.DoesNotContain(Limite.TemperaturaDoProcessador, Limites(Vezes(_ => Normal with { CpuTemp = 94 })));
        Assert.Equal(Limite.TemperaturaDoProcessador,
            Limites(Vezes(i => Normal with { CpuTemp = i < 40 ? 94 : 70, CpuMhz = i < 40 ? 3000 : 4500 }))[0]);
        Assert.Equal(Limite.TemperaturaDaPlaca, Limites(Vezes(_ => Normal with { GpuTemp = 92 }))[0]);
    }

    [Fact]
    public void ApontaMemoriaCheia()
    {
        var conclusoes = Limites(Vezes(i => Variando(i) with { Ram = 0.95, Vram = 0.98, GpuUso = 99 }));

        Assert.Equal([Limite.Memoria, Limite.MemoriaDeVideo, Limite.PlacaDeVideo], conclusoes);
    }

    [Fact]
    public void FicaComOProgramaQueMaisApareceu()
    {
        var medicao = new Medicao();
        for (int i = 0; i < 5; i++) medicao.Adicionar(Normal with { Jogo = "navegador" });
        for (int i = 0; i < 9; i++) medicao.Adicionar(Normal);

        Assert.Equal(9, medicao.Principais.Count);
        Assert.Equal("jogo", medicao.Principais[0].Jogo);
        Assert.Empty(new Medicao().Principais);
    }

    [Fact]
    public void LeAPlacaMaisOcupadaEONucleoMaisCheio()
    {
        var resumo = new Resumo(60, 30, null, 4000, 40, 3, null, 300, null, null, null, null, null, null);
        Leitura[] tudo =
        [
            new("CPU", "CPU Total", "Load", 30), new("CPU", "CPU Core #1", "Load", 20), new("CPU", "CPU Core #2", "Load", 97),
            new("Integrada", "GPU Core", "Load", 3), new("Dedicada", "GPU Core", "Load", 88),
            new("Dedicada", "GPU Core", "Temperature", 71), new("Dedicada", "GPU Core", "Clock", 1800),
            new("Dedicada", "GPU Memory Used", "SmallData", 4096), new("Dedicada", "GPU Memory Total", "SmallData", 8192),
        ];

        var a = Gargalo.Amostrar(new Fps("jogo", 90, 50, 11, []), resumo, tudo, 0.7);

        Assert.Equal((97f, 88f, 71f, 1800f), (a.CpuNucleo!.Value, a.GpuUso!.Value, a.GpuTemp!.Value, a.GpuMhz!.Value));
        Assert.Equal(0.5, a.Vram);
    }
}

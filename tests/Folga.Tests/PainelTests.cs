using Folga.Core;

namespace Folga.Tests;

public class PainelTests
{
    [Fact]
    public void PadraoUsaMedidasEEstilosQueExistem()
    {
        Assert.Equal(Painel.Medidores.Length, Painel.Medidores.Select(m => m.Id).Distinct().Count());
        Assert.All(Painel.Padrao(), b => Assert.True(Painel.Achar(b.Medida) != null && Painel.Estilos.Contains(b.Estilo)));
    }

    [Fact]
    public void MoveOBlocoParaOLugarDoOutro()
    {
        var lista = new List<string> { "a", "b", "c", "d" };

        Painel.Mover(lista, 0, 2);
        Assert.Equal(["b", "c", "a", "d"], lista);
        Painel.Mover(lista, 3, 0);
        Assert.Equal(["d", "b", "c", "a"], lista);
        Painel.Mover(lista, 1, 9);
        Painel.Mover(lista, -1, 0);
        Assert.Equal(["d", "b", "c", "a"], lista);
    }

    [Fact]
    public void BlocosSaoGuardadosNasPreferencias()
    {
        using var c = new Caixa();
        string arquivo = Path.Combine(c.Raiz, "config.json");
        var config = new Config { BlocosDoPainel = [new() { Medida = "ram", Estilo = "Número", Cor = "Rosa", Largo = true }] };
        config.Salvar(arquivo);

        var bloco = Assert.Single(Config.Carregar(arquivo).BlocosDoPainel);
        Assert.Equal(("ram", "Número", "Rosa", true), (bloco.Medida, bloco.Estilo, bloco.Cor, bloco.Largo));
    }
}

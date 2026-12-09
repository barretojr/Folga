using Folga.Core;

namespace Folga.Tests;

public class PecasDaNuvemTests
{
    // Só os casos recusados e o catálogo igual ao do app: trocar de verdade mudaria o catálogo dos outros testes.
    [Fact]
    public void CatalogoVelhoOuQuebradoNaoSubstituiODoApp()
    {
        var antes = Calculadora.Catalogo;
        string Json(string mes, string processador) =>
            $$"""{"atualizado":"{{mes}}","processadores":[{"nome":"{{processador}}","indice":1}],"placas":[{"nome":"X","indice":1}]}""";

        Assert.False(Calculadora.Usar("isto não é json"));
        Assert.False(Calculadora.Usar("""{"atualizado":"01/2099","processadores":[],"placas":[]}"""));
        Assert.False(Calculadora.Usar(Json("01/2099", "Core")));
        Assert.False(Calculadora.Usar(Json("01/2020", "Ryzen 5 5600")));
        Assert.Same(antes, Calculadora.Catalogo);
    }

    [Fact]
    public void ODoAppPassaNaPropriaConferencia()
    {
        using var arquivo = typeof(Calculadora).Assembly.GetManifestResourceStream("pecas.json")!;
        using var leitor = new StreamReader(arquivo);
        int processadores = Calculadora.Catalogo.Processadores.Count;
        Assert.True(Calculadora.Usar(leitor.ReadToEnd()));
        Assert.Equal(processadores, Calculadora.Catalogo.Processadores.Count);
    }
}

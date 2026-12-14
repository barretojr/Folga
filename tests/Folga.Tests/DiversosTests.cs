using Folga.Core;

namespace Folga.Tests;

public class DiversosTests
{
    [Fact]
    public void MedeEspacoSemSeguirJuncao()
    {
        using var c = new Caixa();
        string alvo = Path.Combine(c.Raiz, "medir");
        c.Criar(Path.Combine(alvo, "raiz.bin"), 100);
        c.Criar(Path.Combine(alvo, "grande", "a.bin"), 5000);
        c.Criar(Path.Combine(alvo, "grande", "fundo", "b.bin"), 300);
        c.Criar(Path.Combine(alvo, "pequena", "c.bin"), 50);
        c.Criar(Path.Combine(c.Raiz, "fora", "enorme.bin"), 100_000);
        c.Juncao(Path.Combine(alvo, "atalho"), Path.Combine(c.Raiz, "fora"));

        var a = Espaco.Analisar(alvo);

        Assert.Equal(5450, a.Raiz.Tamanho);
        Assert.Equal(4, a.Raiz.Arquivos);
        Assert.Equal(["grande", "pequena"], a.Raiz.Pastas.Select(p => p.Nome));
        Assert.Equal(5300, a.Raiz.Pastas[0].Tamanho);
        Assert.Equal(Path.Combine(alvo, "grande", "fundo"), a.Raiz.Pastas[0].Pastas[0].Caminho);
        Assert.Equal("a.bin", Path.GetFileName(a.Maiores[0].Caminho));
        Assert.Equal("raiz.bin", Path.GetFileName(Assert.Single(Espaco.ArquivosDe(alvo)).Caminho));
    }

    [Fact]
    public void ConfigGravaELe()
    {
        using var c = new Caixa();
        string arquivo = Path.Combine(c.Raiz, "config.json");
        Assert.Empty(Config.Carregar(arquivo).Grupo);

        new Config { Grupo = ["discord"], AtalhoPainel = "Ctrl+Alt+K" }.Salvar(arquivo);

        var lida = Config.Carregar(arquivo);
        Assert.Equal(["discord"], lida.Grupo);
        Assert.Equal("Ctrl+Alt+K", lida.AtalhoPainel);

        File.WriteAllText(arquivo, "{ quebrado");
        Assert.Equal("Ctrl+Alt+F9", Config.Carregar(arquivo).AtalhoPainel);

        // Opção que o app deixou de ter continua no arquivo de quem atualiza: não pode zerar o resto.
        File.WriteAllText(arquivo, """{"MinutosEntreProcuras":60,"ReceberTestes":true}""");
        Assert.True(Config.Carregar(arquivo).ReceberTestes);

        // Arquivo pela metade: começa do zero, mas o que havia fica guardado.
        File.WriteAllText(arquivo, "{\"Receber");
        Assert.False(Config.Carregar(arquivo).ReceberTestes);
        Assert.Equal("{\"Receber", File.ReadAllText(arquivo + ".quebrado"));
    }

    [Theory]
    [InlineData("\"C:\\a b\\x.exe\" -min", "C:\\a b\\x.exe")]
    [InlineData("C:\\a b\\x.exe --silent", "C:\\a b\\x.exe")]
    public void ExtraiOExecutavelDaLinhaDeInicializacao(string linha, string esperado) =>
        Assert.Equal(esperado, Inicializacao.Executavel(linha));
}

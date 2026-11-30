using Folga.Core;

namespace Folga.Tests;

public class RemocaoSeguraTests
{
    private static Remocao Apagar(Caixa c, string arquivo, long? tamanho = null, DateTime? data = null)
    {
        string real = Path.Combine(RemocaoSegura.CaminhoReal(c.Raiz)!, Path.GetRelativePath(c.Raiz, arquivo));
        var info = new FileInfo(arquivo);
        return RemocaoSegura.Arquivo(arquivo, real, tamanho ?? info.Length, data ?? info.LastWriteTimeUtc);
    }

    private static string Real(Caixa c, string pasta) =>
        Path.Combine(RemocaoSegura.CaminhoReal(c.Raiz)!, Path.GetRelativePath(c.Raiz, pasta));

    [Fact]
    public void ApagaOArquivoIgualAoAnalisado()
    {
        using var c = new Caixa();
        string f = c.Criar(Path.Combine(c.Raiz, "cache", "a"));

        Assert.Equal(Remocao.Apagado, Apagar(c, f));
        Assert.False(File.Exists(f));
    }

    [Fact]
    public void FicaSeOTamanhoOuADataMudaram()
    {
        using var c = new Caixa();
        string f = c.Criar(Path.Combine(c.Raiz, "cache", "a"));

        Assert.Equal(Remocao.Mantido, Apagar(c, f, tamanho: 11));
        Assert.Equal(Remocao.Mantido, Apagar(c, f, data: File.GetLastWriteTimeUtc(f).AddSeconds(-1)));
        Assert.True(File.Exists(f));
    }

    [Fact]
    public void SomenteLeituraFica()
    {
        using var c = new Caixa();
        string f = c.Criar(Path.Combine(c.Raiz, "cache", "a"));
        File.SetAttributes(f, FileAttributes.ReadOnly);

        Assert.Equal(Remocao.Mantido, Apagar(c, f));
        Assert.True(File.Exists(f));
    }

    [Fact]
    public void ArquivoSendoGravadoNaoSai()
    {
        using var c = new Caixa();
        string f = c.Criar(Path.Combine(c.Raiz, "cache", "a"));
        using (new FileStream(f, FileMode.Open, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete))
            Assert.Equal(Remocao.Falhou, Apagar(c, f));

        Assert.True(File.Exists(f));
    }

    [Fact]
    public void PastaNoLugarDoArquivoFica()
    {
        using var c = new Caixa();
        string pasta = Directory.CreateDirectory(Path.Combine(c.Raiz, "cache", "pasta")).FullName;

        var r = RemocaoSegura.Arquivo(pasta, Real(c, pasta), 0, Directory.GetLastWriteTimeUtc(pasta));

        Assert.NotEqual(Remocao.Apagado, r);
        Assert.True(Directory.Exists(pasta));
    }

    [Fact]
    public void ApagaCaminhoMaiorQue260Caracteres()
    {
        using var c = new Caixa();
        string f = c.Criar(Path.Combine(c.Raiz, new string('a', 120), new string('b', 120), new string('c', 60)));

        Assert.True(f.Length > 260);
        Assert.Equal(Remocao.Apagado, Apagar(c, f));
        Assert.False(File.Exists(f));
    }

    [Fact]
    public void SoRemovePastaVaziaNoLugarEsperado()
    {
        using var c = new Caixa();
        string cheia = Path.GetDirectoryName(c.Criar(Path.Combine(c.Raiz, "cheia", "a")))!;
        string vazia = Directory.CreateDirectory(Path.Combine(c.Raiz, "vazia")).FullName;

        Assert.False(RemocaoSegura.PastaVazia(cheia, Real(c, cheia)));
        Assert.False(RemocaoSegura.PastaVazia(vazia, Real(c, cheia)));
        Assert.True(Directory.Exists(vazia));
        Assert.True(RemocaoSegura.PastaVazia(vazia, Real(c, vazia)));
        Assert.False(Directory.Exists(vazia));
        Assert.True(Directory.Exists(cheia));
    }

    [Fact]
    public void JuncaoNaoSaiEOCaminhoRealApontaParaODestino()
    {
        using var c = new Caixa();
        string destino = Directory.CreateDirectory(Path.Combine(c.Raiz, "destino")).FullName;
        string juncao = Path.Combine(c.Raiz, "juncao");
        c.Juncao(juncao, destino);

        Assert.False(RemocaoSegura.PastaVazia(juncao, Real(c, juncao)));
        Assert.True(Directory.Exists(juncao));
        Assert.Equal(RemocaoSegura.CaminhoReal(destino), RemocaoSegura.CaminhoReal(juncao));
        Assert.Null(RemocaoSegura.CaminhoReal(Path.Combine(c.Raiz, "nao-existe")));
    }
}

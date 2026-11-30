using Folga.Core;

namespace Folga.Tests;

public class LimpezaTests
{
    private static readonly List<Regra> Regras = LeitorDeRegras.Embutidas().Regras;
    private static Regra R(string id) => Regras.Single(r => r.Id == id);
    private static Limpador Limpador(Caixa c, params string[] abertos) => new(c.Pastas, () => abertos, elevado: false);

    private static string Chrome(Caixa c, params string[] partes) =>
        Path.Combine([c.Pastas.LocalAppData, "Google", "Chrome", "User Data", .. partes]);

    [Fact]
    public void LimpaOCacheDoChromeEPreservaOPerfil()
    {
        using var c = new Caixa();
        var apagar = new[]
        {
            c.Criar(Chrome(c, "Default", "Cache", "a")),
            c.Criar(Chrome(c, "Default", "Code Cache", "js", "b")),
            c.Criar(Chrome(c, "Profile 1", "GPUCache", "c")),
            c.Criar(Chrome(c, "ShaderCache", "d")),
        };
        var manter = new[]
        {
            c.Criar(Chrome(c, "Default", "Cookies")),
            c.Criar(Chrome(c, "Default", "Login Data")),
            c.Criar(Chrome(c, "Default", "Extensions", "x", "manifest.json")),
            c.Criar(Chrome(c, "Outra Coisa", "Cache", "e")),
        };

        var limpador = Limpador(c);
        var achado = limpador.Analisar(R("browser.chrome-cache"));
        Assert.Equal(apagar.Order(), achado.Arquivos.Select(a => a.Caminho).Order());
        Assert.All(apagar, f => Assert.True(File.Exists(f), "analisar não pode apagar"));

        var r = limpador.Limpar(achado);

        Assert.Equal(StatusLimpeza.Limpo, r.Status);
        Assert.Equal(4, r.Apagados);
        Assert.Equal(40, r.Bytes);
        Assert.All(apagar, f => Assert.False(File.Exists(f)));
        Assert.All(manter, f => Assert.True(File.Exists(f), f));
        Assert.True(Directory.Exists(Chrome(c, "Default", "Cache")), "a pasta raiz fica");
        Assert.False(Directory.Exists(Chrome(c, "Default", "Code Cache", "js")), "subpasta esvaziada sai");
    }

    [Fact]
    public void NaoApagaComOAppAberto()
    {
        using var c = new Caixa();
        string f = c.Criar(Chrome(c, "Default", "Cache", "a"));
        var limpador = Limpador(c, "chrome.exe");

        var achado = limpador.Analisar(R("browser.chrome-cache"));
        var r = limpador.Limpar(achado);

        Assert.Equal(["chrome.exe"], achado.Abertos);
        Assert.Equal(StatusLimpeza.Bloqueado, r.Status);
        Assert.True(File.Exists(f));
    }

    [Fact]
    public void SemConseguirListarProcessosNaoApaga()
    {
        using var c = new Caixa();
        string f = c.Criar(Chrome(c, "Default", "Cache", "a"));
        var cego = new Limpador(c.Pastas, () => throw new InvalidOperationException(), elevado: false);

        var r = cego.Limpar(cego.Analisar(R("browser.chrome-cache")));

        Assert.Equal(StatusLimpeza.Bloqueado, r.Status);
        Assert.True(File.Exists(f));
    }

    [Fact]
    public void NaoSegueJuncaoParaForaDoCache()
    {
        using var c = new Caixa();
        string precioso = c.Criar(Path.Combine(c.Raiz, "fora", "foto.jpg"));
        c.Criar(Chrome(c, "Default", "Cache", "a"));
        c.Juncao(Chrome(c, "Default", "Cache", "atalho"), Path.GetDirectoryName(precioso)!);
        // A própria raiz sendo uma junção também é ignorada.
        c.Juncao(Chrome(c, "Default", "GPUCache"), Path.GetDirectoryName(precioso)!);

        var limpador = Limpador(c);
        var achado = limpador.Analisar(R("browser.chrome-cache"));
        limpador.Limpar(achado);

        Assert.Single(achado.Arquivos);
        Assert.True(File.Exists(precioso));
    }

    [Fact]
    public void PastaTrocadaPorJuncaoDepoisDaAnaliseNaoEAtravessada()
    {
        using var c = new Caixa();
        string noCache = c.Criar(Chrome(c, "Default", "Cache", "sub", "a"), diasAtras: 1);
        string fora = c.Criar(Path.Combine(c.Raiz, "fora", "a"), diasAtras: 1);
        File.SetLastWriteTimeUtc(fora, File.GetLastWriteTimeUtc(noCache)); // mesmo tamanho e data
        var limpador = Limpador(c);
        var achado = limpador.Analisar(R("browser.chrome-cache"));

        Directory.Delete(Path.GetDirectoryName(noCache)!, recursive: true);
        c.Juncao(Path.GetDirectoryName(noCache)!, Path.GetDirectoryName(fora)!);
        var r = limpador.Limpar(achado);

        Assert.Equal(0, r.Apagados);
        Assert.Equal(1, r.Mantidos);
        Assert.True(File.Exists(fora));
    }

    [Fact]
    public void ArquivoQueMudouDepoisDaAnaliseFica()
    {
        using var c = new Caixa();
        string a = c.Criar(Chrome(c, "Default", "Cache", "a"));
        string b = c.Criar(Chrome(c, "Default", "Cache", "b"));
        var limpador = Limpador(c);
        var achado = limpador.Analisar(R("browser.chrome-cache"));

        File.WriteAllBytes(a, new byte[999]);
        var r = limpador.Limpar(achado);

        Assert.Equal(StatusLimpeza.Parcial, r.Status);
        Assert.True(File.Exists(a));
        Assert.False(File.Exists(b));
    }

    [Fact]
    public void SomenteLeituraERepositorioFicam()
    {
        using var c = new Caixa();
        string travado = c.Criar(Path.Combine(c.Pastas.LocalAppData, "CrashDumps", "travado.dmp"));
        File.SetAttributes(travado, FileAttributes.ReadOnly);
        string git = c.Criar(Path.Combine(c.Pastas.LocalAppData, "CrashDumps", "proj", ".git", "HEAD"));
        string comum = c.Criar(Path.Combine(c.Pastas.LocalAppData, "CrashDumps", "comum.dmp"));
        var limpador = Limpador(c);

        limpador.Limpar(limpador.Analisar(R("system.crash-dumps")));

        Assert.True(File.Exists(travado));
        Assert.True(File.Exists(git));
        Assert.False(File.Exists(comum));
    }

    [Fact]
    public void TemporariosSoOsAntigos()
    {
        using var c = new Caixa();
        string antigo = c.Criar(Path.Combine(c.Pastas.Temp, "instalador", "velho.bin"), diasAtras: 10);
        string novo = c.Criar(Path.Combine(c.Pastas.Temp, "novo.bin"));
        string vazia = Directory.CreateDirectory(Path.Combine(c.Pastas.Temp, "ja-era-vazia")).FullName;
        string doFolga = c.Criar(Path.Combine(c.Pastas.Temp, ".net", "Folga", "abc", "lib.dll"), diasAtras: 10);
        var limpador = Limpador(c);

        limpador.Limpar(limpador.Analisar(R("system.user-temp")));

        Assert.True(File.Exists(doFolga), "não apaga as próprias bibliotecas");
        Assert.False(File.Exists(antigo));
        Assert.False(Directory.Exists(Path.GetDirectoryName(antigo)));
        Assert.True(File.Exists(novo));
        Assert.True(Directory.Exists(vazia), "só remove pasta que a própria limpeza esvaziou");
        Assert.True(Directory.Exists(c.Pastas.Temp));
    }

    [Fact]
    public void EmDownloadsSoSaemDownloadsParciaisAbandonados()
    {
        using var c = new Caixa();
        string D(params string[] p) => Path.Combine([c.Pastas.Downloads, .. p]);
        string parcial = c.Criar(D("filme.crdownload"), diasAtras: 30);
        string recente = c.Criar(D("agora.crdownload"));
        string documento = c.Criar(D("contrato.pdf"), diasAtras: 300);
        string fundo = c.Criar(D("1", "2", "3", "4", "x.part"), diasAtras: 30);
        var limpador = Limpador(c);

        var regra = R("system.stale-partial-downloads");
        Assert.False(regra.MarcadaPorPadrao);
        limpador.Limpar(limpador.Analisar(regra));

        Assert.False(File.Exists(parcial));
        Assert.True(File.Exists(recente));
        Assert.True(File.Exists(documento));
        Assert.True(File.Exists(fundo));
    }

    [Fact]
    public void HistoricoGravaELe()
    {
        using var c = new Caixa();
        string arquivo = Path.Combine(c.Raiz, "historico.jsonl");
        Historico.Anotar(new Limpado(R("system.user-temp"), StatusLimpeza.Limpo, 123, 1, 0, 0, []), arquivo);

        var h = Assert.Single(Historico.Ler(arquivo: arquivo));
        Assert.Equal(123, h.Bytes);
        Assert.Equal("system.user-temp", h.Regra);
    }
}

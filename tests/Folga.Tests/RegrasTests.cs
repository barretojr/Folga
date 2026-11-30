using Folga.Core;

namespace Folga.Tests;

public class RegrasTests
{
    private static readonly Catalogacao Cat = LeitorDeRegras.Embutidas();

    [Fact]
    public void TodasAsRegrasCarregamComTextoEmPortugues()
    {
        Assert.Empty(Cat.Recusadas);
        Assert.Equal(99, Cat.Regras.Count);
        Assert.All(Cat.Regras, r => Assert.NotEqual(r.Id, r.Nome));
        Assert.All(Cat.Regras.Where(r => r.MarcadaPorPadrao), r => Assert.Equal(Risco.Seguro, r.Risco));
    }

    [Fact]
    public void ProtecaoNaoBarraNenhumaPastaFixaDasRegrasNesteComputador()
    {
        var pastas = Pastas.Atuais();
        var barradas = (from r in Cat.Regras
                        from def in r.Raizes
                        where !def.FilhosDiretos
                        let partes = def.Modelo.Split('/')
                        let raiz = Path.Combine([pastas.Variavel(partes[0]), .. partes.Skip(1)])
                        where !Protecao.RaizPermitida(raiz, r.Id, pastas)
                        select $"{r.Id}: {raiz}").ToList();
        Assert.Empty(barradas);
    }

    private const string Base = """
        id = "teste.x"
        schema_version = 3
        rule_version = 1
        platform = "windows"
        category = "system"
        risk = "safe"
        default_selected = true
        required_stopped_processes = []
        [[roots]]
        template = "${local_app_data}/X/Cache"
        [matcher]
        kind = "all"
        [execution]
        kind = "deleteMatchingContents"
        requires_app_close = false
        [verification]
        lifecycle = "verified"
        """;

    [Fact]
    public void RegraBaseDoTesteEValida() => Assert.Equal("teste.x", LeitorDeRegras.Ler(Base).Id);

    [Theory]
    [InlineData("kind = \"all\"", "kind = \"regex\"")]
    [InlineData("kind = \"all\"", "kind = \"all\"\nvalues = [\"a\"]")]
    [InlineData("${local_app_data}/X/Cache", "C:/Windows")]
    [InlineData("${local_app_data}/X/Cache", "${local_app_data}/../..")]
    [InlineData("${local_app_data}/X/Cache", "${windir}/Temp")]
    [InlineData("${local_app_data}/X/Cache", "${windows}/Temp")]
    [InlineData("platform = \"windows\"", "platform = \"macos\"")]
    [InlineData("schema_version = 3", "schema_version = 4")]
    [InlineData("kind = \"deleteMatchingContents\"", "kind = \"runCommand\"")]
    [InlineData("lifecycle = \"verified\"", "lifecycle = \"candidate\"")]
    [InlineData("risk = \"safe\"", "risk = \"safe\"\nnovidade = true")]
    public void LeitorRecusaOQueNaoEntende(string de, string para) =>
        Assert.ThrowsAny<Exception>(() => LeitorDeRegras.Ler(Base.Replace(de, para)));

    [Fact]
    public void Filtros()
    {
        var agora = DateTime.UtcNow;
        bool A(Filtro f, string rel, int dias = 0) => f.Aceita(rel, agora.AddDays(-dias), agora);

        Assert.True(A(new Filtro.MaisVelhoQue(3), "a", 4));
        Assert.False(A(new Filtro.MaisVelhoQue(3), "a", 2));
        Assert.True(A(new Filtro.Extensao(["tmp"]), @"x\y.TMP"));
        Assert.False(A(new Filtro.Extensao(["tmp"]), @"x\tmp"));
        Assert.True(A(new Filtro.Padrao(["thumbcache_*.db"]), "thumbcache_32.db"));
        Assert.False(A(new Filtro.Padrao(["thumbcache_*.db"]), "thumbcache_32.dbx"));
        Assert.True(A(new Filtro.Segmento(["Cache"]), @"Default\cache\f"));
        Assert.False(A(new Filtro.Segmento(["Cache"]), @"Default\CacheX\f"));
        Assert.True(A(new Filtro.AteProfundidade(2), @"a\b"));
        Assert.False(A(new Filtro.AteProfundidade(2), @"a\b\c"));
        Assert.False(A(new Filtro.Nao(new Filtro.Nome(["ccache.conf"])), "CCACHE.CONF"));
        Assert.False(A(new Filtro.Todos([new Filtro.Tudo(), new Filtro.Extensao(["a"])]), "x.b"));
    }

    [Fact]
    public void PastasImportantesNuncaSaoRaizDeLimpeza()
    {
        using var c = new Caixa();
        var p = c.Pastas;
        bool Pode(string raiz, string id = "teste.x") => Protecao.RaizPermitida(raiz, id, p);

        Assert.False(Pode(@"C:\"));
        Assert.False(Pode(p.Home));
        Assert.False(Pode(p.LocalAppData));
        Assert.False(Pode(Path.GetDirectoryName(p.LocalAppData)!));
        Assert.False(Pode(p.Downloads));
        Assert.False(Pode(Path.Combine(p.Downloads, "x")));
        Assert.False(Pode(Path.Combine(p.Home, "Documents", "x", "Cache")));
        Assert.False(Pode(Path.Combine(p.Home, "source", "app", "Cache")));
        Assert.False(Pode(Path.Combine(p.Home, ".ssh")));
        Assert.False(Pode(Path.Combine(p.Home, "OneDrive - Empresa", "Cache")));
        Assert.False(Pode(Path.Combine(p.LocalAppData, "x", ".git", "objects")));
        Assert.False(Pode(Path.Combine(c.Raiz, "Windows", "System32")));
        Assert.True(Pode(Path.Combine(p.LocalAppData, "X", "Cache")));
        Assert.True(Pode(p.Temp));
        Assert.True(Pode(p.Downloads, "system.stale-partial-downloads"));
    }
}

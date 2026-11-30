using Folga.Core;

namespace Folga.Tests;

public class RegrasTests
{
    private static readonly List<Regra> Comuns = LeitorDeRegras.Embutidas().Regras;

    [Fact]
    public void CatalogoEhCoerente()
    {
        var todas = Comuns.Concat(RegrasDoSistema.Todas()).ToList();

        Assert.Equal(todas.Count, todas.Select(r => r.Id).Distinct().Count());
        Assert.All(todas, r =>
        {
            Assert.NotEmpty(r.Nome);
            Assert.NotEmpty(r.Impacto);
            Assert.NotEmpty(r.Raizes);
            Assert.Contains(r.Categoria, new[] { "system", "browser", "application", "development" });
        });
        Assert.All(todas.Where(r => r.MarcadaPorPadrao), r => Assert.Equal(Risco.Seguro, r.Risco));
        Assert.DoesNotContain(Comuns, r => r.Id.StartsWith(RegrasDoSistema.Prefixo));
    }

    [Fact]
    public void RegrasComunsSoUsamPastasDoUsuario()
    {
        Assert.All(Comuns.SelectMany(r => r.Raizes), o => Assert.NotEqual(PastaBase.Windows, o.Base));
        Assert.All(Comuns.Where(r => r.Raizes.Any(o => o.Base == PastaBase.Downloads)),
                   r => Assert.Equal(LeitorDeRegras.DownloadsParciais, r.Id));
        Assert.All(Comuns.SelectMany(r => r.Raizes), o =>
        {
            var trechos = o.Caminho.Split('/', '|');
            Assert.DoesNotContain("..", trechos);
            Assert.DoesNotContain("*", trechos.Take(1));
        });
    }

    [Fact]
    public void ProtecaoAceitaAsPastasDasRegrasNumComputadorComum()
    {
        using var c = new Caixa();
        var barradas = (from r in Comuns
                        from o in r.Raizes
                        let primeiras = o.Caminho.Split('/', StringSplitOptions.RemoveEmptyEntries)
                                                 .Select(t => t.Split('|')[0].Replace("*", "x"))
                        let raiz = Path.Combine([c.Pastas.De(o.Base), .. primeiras])
                        where !Protecao.RaizPermitida(raiz, r.Id, c.Pastas)
                        select $"{r.Id}: {raiz}").ToList();
        Assert.Empty(barradas);
    }

    [Fact]
    public void PastasImportantesNuncaSaoRaizDeLimpeza()
    {
        using var c = new Caixa();
        var p = c.Pastas;
        bool Pode(string raiz, string id = "teste.x") => Protecao.RaizPermitida(raiz, id, p);

        Assert.False(Pode(Path.GetPathRoot(c.Raiz)!));
        Assert.False(Pode(c.Raiz));
        Assert.False(Pode(p.Home));
        Assert.False(Pode(p.LocalAppData));
        Assert.False(Pode(Path.GetDirectoryName(p.LocalAppData)!));
        Assert.False(Pode(p.RoamingAppData));
        Assert.False(Pode(p.ProgramData));
        Assert.False(Pode(Path.Combine(p.LocalAppData, "Microsoft")));
        Assert.False(Pode(Path.Combine(p.LocalAppData, "Packages")));
        Assert.False(Pode(p.Downloads));
        Assert.False(Pode(Path.Combine(p.Downloads, "x")));
        Assert.False(Pode(Path.Combine(p.Downloads, "x"), LeitorDeRegras.DownloadsParciais));
        Assert.False(Pode(Path.Combine(p.Home, "Documents", "x", "Cache")));
        Assert.False(Pode(Path.Combine(p.Home, "source", "app", "Cache")));
        Assert.False(Pode(Path.Combine(p.Home, ".ssh")));
        Assert.False(Pode(Path.Combine(p.Home, "OneDrive - Empresa", "Cache")));
        Assert.False(Pode(Path.Combine(p.LocalAppData, "x", ".git", "objects")));
        Assert.False(Pode(Path.Combine(p.LocalAppData, "x", "..", "..")));
        Assert.False(Pode(Path.Combine(c.Raiz, "Windows", "System32")));
        Assert.False(Pode(Path.Combine("relativa", "Cache")));
        Assert.True(Pode(Path.Combine(p.LocalAppData, "X", "Cache")));
        Assert.True(Pode(p.Temp));
        Assert.True(Pode(p.Downloads, LeitorDeRegras.DownloadsParciais));
    }

    [Fact]
    public void TemporarioApontadoParaPastaAmplaEhRecusado()
    {
        using var c = new Caixa();
        foreach (var temp in new[] { c.Pastas.Home, c.Pastas.LocalAppData, c.Pastas.Downloads,
                                     Path.Combine(c.Pastas.Home, "Documents"), c.Pastas.Windows, Path.GetPathRoot(c.Raiz)! })
        {
            var pastas = c.Pastas with { Temp = temp };
            Assert.False(Protecao.RaizPermitida(temp, "system.user-temp", pastas), temp);
        }
    }

    [Fact]
    public void RegraDeAdministradorNaoRodaSemSerAdministrador()
    {
        using var c = new Caixa();
        c.Criar(Path.Combine(c.Pastas.Windows, "Temp", "velho.tmp"), diasAtras: 30);
        var comum = new Limpador(c.Pastas, () => [], elevado: false);

        Assert.All(RegrasDoSistema.Todas(), r => Assert.Empty(comum.Analisar(r).Arquivos));
    }

    [Fact]
    public void CuringaDePerfilNaoSegueJuncao()
    {
        using var c = new Caixa();
        string fora = Path.Combine(c.Raiz, "fora");
        string precioso = c.Criar(Path.Combine(fora, "Cache", "a"));
        c.Juncao(Path.Combine(c.Pastas.LocalAppData, "Google", "Chrome", "User Data", "Profile 9"), fora);
        var limpador = new Limpador(c.Pastas, () => [], elevado: false);

        var achado = limpador.Analisar(Comuns.Single(r => r.Id == "browser.chrome-cache"));

        Assert.Empty(achado.Arquivos);
        Assert.True(File.Exists(precioso));
    }

    [Fact]
    public void AppAbertoNoMeioDaLimpezaInterrompe()
    {
        using var c = new Caixa();
        string perfil = Path.Combine(c.Pastas.LocalAppData, "Google", "Chrome", "User Data", "Default", "Cache");
        c.Criar(Path.Combine(perfil, "a"));
        c.Criar(Path.Combine(perfil, "b"));
        bool aberto = false;
        var limpador = new Limpador(c.Pastas, () => aberto ? ["CHROME.EXE"] : [], elevado: false);
        var achado = limpador.Analisar(Comuns.Single(r => r.Id == "browser.chrome-cache"));

        var r = limpador.Limpar(achado, andou: _ => { aberto = true; Thread.Sleep(1100); });

        Assert.Equal(StatusLimpeza.Bloqueado, r.Status);
        Assert.Equal(1, r.Apagados);
        Assert.Single(Directory.GetFiles(perfil));
    }

    [Fact]
    public void HistoricoAntigoContinuaSendoLido()
    {
        using var c = new Caixa();
        string arquivo = Path.Combine(c.Raiz, "historico.jsonl");
        File.WriteAllLines(arquivo,
        [
            """{"Quando":"2026-11-29T21:15:00.1234567-03:00","Regra":"app.regra-que-nao-existe-mais","Nome":"Antiga","Status":"Limpo","Bytes":42,"Apagados":2,"Mantidos":0,"Falhas":0}""",
            "linha estragada",
            "{}",
            """{"Quando":"2026-11-30T01:00:00-03:00","Regra":"system.user-temp","Nome":"Nova","Status":"Parcial","Bytes":7,"Apagados":1,"Mantidos":1,"Falhas":0}""",
        ]);

        var h = Historico.Ler(arquivo: arquivo);

        Assert.Equal(["Nova", "Antiga"], h.Select(r => r.Nome));
        Assert.Equal(42, h[1].Bytes);
        Assert.Equal("Nova", Assert.Single(Historico.Ler(1, arquivo)).Nome);
    }
}

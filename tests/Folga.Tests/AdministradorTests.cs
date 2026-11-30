using System.Xml.Linq;
using Folga.Core;

namespace Folga.Tests;

public class AdministradorTests
{
    [Fact]
    public void RemocaoSeguraNaoApagaAtravesDeJuncao()
    {
        using var c = new Caixa();
        string dentro = Path.Combine(c.Raiz, "cache");
        string alvo = c.Criar(Path.Combine(c.Raiz, "fora", "importante.dll"));
        string comum = c.Criar(Path.Combine(dentro, "comum.bin"));
        c.Juncao(Path.Combine(dentro, "atalho"), Path.GetDirectoryName(alvo)!);
        string desviado = Path.Combine(dentro, "atalho", "importante.dll");
        string real = RemocaoSegura.CaminhoReal(dentro)!;

        // Mesmo com tamanho e data certos, o que foi aberto não está onde deveria.
        var r = RemocaoSegura.Arquivo(desviado, Path.Combine(real, "atalho", "importante.dll"), 10, File.GetLastWriteTimeUtc(alvo));
        Assert.Equal(Remocao.Mantido, r);
        Assert.True(File.Exists(alvo));

        Assert.Equal(Remocao.Apagado,
            RemocaoSegura.Arquivo(comum, Path.Combine(real, "comum.bin"), 10, File.GetLastWriteTimeUtc(comum)));
        Assert.False(File.Exists(comum));
        Assert.Equal(Remocao.JaNaoExiste, RemocaoSegura.Arquivo(comum, comum, 10, DateTime.UtcNow));
    }

    [Fact]
    public void RegrasDoSistemaSoAlcancamAsPastasFixas()
    {
        using var c = new Caixa();
        var p = c.Pastas;
        var regras = RegrasDoSistema.Todas();

        Assert.Equal(4, regras.Count);
        Assert.All(regras, r => Assert.All(RegrasDoSistema.Raizes(r.Id, p),
                                           raiz => Assert.True(Protecao.RaizPermitida(raiz, r.Id, p), raiz)));
        Assert.False(Protecao.RaizPermitida(p.Windows, "admin.temp-do-windows", p));
        Assert.False(Protecao.RaizPermitida(Path.Combine(p.Windows, "System32"), "admin.temp-do-windows", p));
        Assert.False(Protecao.RaizPermitida(Path.Combine(p.Windows, "Temp", "x"), "admin.temp-do-windows", p));
        Assert.False(Protecao.RaizPermitida(Path.Combine(p.Windows, "Temp"), "teste.comum", p));
        Assert.False(Protecao.RaizPermitida(Path.Combine(p.Windows, "Temp"), "admin.inventada", p));
    }

    [Fact]
    public void TemporariosDoWindowsSaemSoOsAntigos()
    {
        using var c = new Caixa();
        string antigo = c.Criar(Path.Combine(c.Pastas.Windows, "Temp", "velho.tmp"), diasAtras: 30);
        string novo = c.Criar(Path.Combine(c.Pastas.Windows, "Temp", "novo.tmp"), diasAtras: 2);
        string sistema = c.Criar(Path.Combine(c.Pastas.Windows, "System32", "velho.dll"), diasAtras: 300);
        var limpador = new Limpador(c.Pastas, () => [], elevado: true);

        var r = limpador.Limpar(limpador.Analisar(RegrasDoSistema.Todas().Single(x => x.Id == "admin.temp-do-windows")));

        Assert.Equal(1, r.Apagados);
        Assert.False(File.Exists(antigo));
        Assert.True(File.Exists(novo));
        Assert.True(File.Exists(sistema));
    }

    [Fact]
    public void ComoAdministradorRecusaPastaBaseQueViraJuncao()
    {
        using var c = new Caixa();
        string alvo = c.Criar(Path.Combine(c.Raiz, "fora", "velho.dll"), diasAtras: 30);
        Directory.Delete(c.Pastas.Temp);
        c.Juncao(c.Pastas.Temp, Path.GetDirectoryName(alvo)!);
        var regra = LeitorDeRegras.Embutidas().Regras.Single(r => r.Id == "system.user-temp");

        var comoAdmin = new Limpador(c.Pastas, () => [], elevado: true);

        Assert.Empty(comoAdmin.Raizes(regra));
        Assert.Empty(comoAdmin.Analisar(regra).Arquivos);
        Assert.True(File.Exists(alvo));
    }

    [Fact]
    public void ComoAdministradorNaoGravaConfiguracaoAtravesDeLink()
    {
        using var c = new Caixa();
        string fora = Directory.CreateDirectory(Path.Combine(c.Raiz, "fora")).FullName;
        string pasta = Path.Combine(c.Raiz, "Folga");
        c.Juncao(pasta, fora);
        string arquivo = Path.Combine(pasta, "config.json");

        Assert.False(Config.PodeGravar(arquivo, elevado: true));
        Assert.True(Config.PodeGravar(arquivo, elevado: false));
        Assert.True(Config.PodeGravar(Path.Combine(fora, "config.json"), elevado: true));
    }

    [Fact]
    public void TarefaDeInicioNaoExpiraENaoDependeDaTomada()
    {
        const string exe = @"C:\Program Files\A & B\Folga.exe";
        var xml = XDocument.Parse(TarefaDeInicio.Xml(exe, @"PC\pessoa"));
        string Valor(string nome) => xml.Descendants().First(e => e.Name.LocalName == nome).Value;

        Assert.Equal(exe, Valor("Command"));
        Assert.Equal("--tray", Valor("Arguments"));
        Assert.Equal("HighestAvailable", Valor("RunLevel"));
        Assert.Equal("PT0S", Valor("ExecutionTimeLimit"));
        Assert.Equal("false", Valor("DisallowStartIfOnBatteries"));
        Assert.Equal("false", Valor("StopIfGoingOnBatteries"));
        Assert.All(xml.Descendants().Where(e => e.Name.LocalName == "UserId"), u => Assert.Equal(@"PC\pessoa", u.Value));
    }
}

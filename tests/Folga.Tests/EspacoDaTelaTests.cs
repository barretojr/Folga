using Folga.Core;
using Xunit;

namespace Folga.Tests;

public class EspacoDaTelaTests
{
    private static readonly Pastas P = new(@"C:\Users\ana", @"C:\Users\ana\AppData\Local\Temp", @"C:\Users\ana\AppData\Local",
                                           @"C:\Users\ana\AppData\Roaming", @"C:\ProgramData")
    {
        Pessoais = [@"C:\Users\ana\Documents"],
        DoSistema = [@"C:\Windows", @"C:\Program Files"],
        Windows = @"C:\Windows",
    };

    [Theory]
    [InlineData(@"C:\")]
    [InlineData(@"C:\Users")]
    [InlineData(@"C:\Users\ana")]
    [InlineData(@"C:\Users\bia")]
    [InlineData(@"C:\Users\ana\AppData")]
    [InlineData(@"C:\Users\ana\Documents")]
    [InlineData(@"C:\Users\ana\Downloads")]
    [InlineData(@"C:\Windows\System32\a.dll")]
    [InlineData(@"D:\Program Files")]
    [InlineData(@"D:\$RECYCLE.BIN")]
    [InlineData(@"D:\Recovery\WindowsRE\a.wim")]
    [InlineData(@"D:\WindowsApps\app\a.exe")]
    [InlineData(@"C:\ProgramData\Microsoft\Windows\x.dat")]
    [InlineData(@"C:\pagefile.sys")]
    [InlineData(@"C:\Users\ana\.ssh\id")]
    public void NaoApaga(string caminho) => Assert.True(ProtecaoDaTela.Protegido(caminho, P));

    [Theory]
    [InlineData(@"D:\GTA VI")]
    [InlineData(@"C:\Users\ana\Documents\video.mp4")]
    [InlineData(@"C:\Users\ana\Downloads\jogo.iso")]
    [InlineData(@"C:\Users\ana\AppData\Local\Coisa")]
    public void Apaga(string caminho) => Assert.False(ProtecaoDaTela.Protegido(caminho, P));

    [Fact]
    public void DonoEOProgramaDaPastaMaisFunda()
    {
        ProgramaInstalado[] lista = [new("Steam", @"D:\Steam", "x", true), new("Jogo", @"D:\Steam\common\Jogo", "x", true)];
        Assert.Equal("Jogo", Programas.Dono(@"D:\Steam\common\Jogo\a.pak", lista, P)?.Nome);
        Assert.Null(Programas.Dono(@"D:\outra", lista, P));
    }

    [Fact]
    public void EmProgramFilesAchaOProgramaNaSubpasta()
    {
        ProgramaInstalado[] lista = [new("Brave", @"C:\Program Files\BraveSoftware\Brave\Application", "x", true)];
        Assert.Equal("Brave", Programas.Dono(@"C:\Program Files\BraveSoftware", lista, P)?.Nome);
        Assert.Null(Programas.Dono(@"C:\Program Files", lista, P));
    }

    [Theory]
    [InlineData("\"C:\\Jogo\\unins.exe\" /S", @"C:\Jogo\unins.exe", "/S")]
    [InlineData(@"C:\Meu Jogo\unins.exe /S", @"C:\Meu Jogo\unins.exe", "/S")]
    [InlineData("MsiExec.exe /I{ABC}", @"C:\Windows\System32\msiexec.exe", "/X{ABC}")]
    public void SeparaODesinstalador(string comando, string programa, string argumentos) =>
        Assert.Equal((programa, argumentos), Programas.Comando(comando, @"C:\Windows\System32"));

    [Fact]
    public void RecusaComandoSemCaminho() => Assert.Null(Programas.Comando("apaga.bat", @"C:\Windows\System32"));

    [Fact]
    public void MedeArvoreFundaEmParalelo()
    {
        var raiz = Directory.CreateTempSubdirectory("folga-espaco");
        try
        {
            for (int a = 0; a < 3; a++)
            for (int b = 0; b < 3; b++)
            {
                var d = Directory.CreateDirectory(Path.Combine(raiz.FullName, $"a{a}", $"b{b}", "c", "d", "e"));
                for (int i = 0; i < 15; i++) File.WriteAllBytes(Path.Combine(d.FullName, $"{i}.bin"), new byte[a * 1000 + b * 100 + i]);
            }
            var r = Espaco.Analisar(raiz.FullName);
            var tudo = raiz.GetFiles("*", SearchOption.AllDirectories);
            Assert.Equal(tudo.Sum(f => f.Length), r.Raiz.Tamanho);
            Assert.Equal(tudo.Length, r.Raiz.Arquivos);
            Assert.Equal(tudo.Select(f => f.Length).OrderByDescending(x => x).Take(100), r.Maiores.Select(m => m.Tamanho));
        }
        finally { raiz.Delete(true); }
    }

    [Fact]
    public void AtualizaDepoisDeApagarSemMedirTudo()
    {
        var raiz = Directory.CreateTempSubdirectory("folga-apagar");
        try
        {
            string Arquivo(string rel, int bytes)
            {
                string c = Path.Combine(raiz.FullName, rel);
                Directory.CreateDirectory(Path.GetDirectoryName(c)!);
                File.WriteAllBytes(c, new byte[bytes]);
                return c;
            }
            var solto = Arquivo(@"a\solto.bin", 100);
            Arquivo(@"a\b\x.bin", 200);
            var meio = Arquivo(@"a\c\y.bin", 400);
            Arquivo(@"a\c\z.bin", 800);
            var r = Espaco.Analisar(raiz.FullName);

            File.Delete(solto);
            File.Delete(meio);
            Directory.Delete(Path.Combine(raiz.FullName, "a", "b"), true);
            Espaco.Atualizar(r, [solto, Path.Combine(raiz.FullName, "a", "c"), Path.Combine(raiz.FullName, "a", "b")]);

            var a = Assert.Single(r.Raiz.Pastas);
            Assert.Equal((800L, 1L), (r.Raiz.Tamanho, r.Raiz.Arquivos));
            Assert.Equal("c", Assert.Single(a.Pastas).Nome);
            Assert.Equal(800, Assert.Single(r.Maiores).Tamanho);
        }
        finally { raiz.Delete(true); }
    }

    [Fact]
    public void LimpezaSoEntraNasPastasDeModeloDeIa()
    {
        Assert.True(Protecao.RaizPermitida(@"C:\Users\ana\.ollama\models", "ia.ollama", P));
        Assert.False(Protecao.RaizPermitida(@"C:\Users\ana\.ollama", "ia.ollama", P));
        Assert.False(Protecao.RaizPermitida(@"C:\Users\ana\projetos", "ia.ollama", P));
    }

    [Fact]
    public void AchaAsAbasCitadas()
    {
        (string, string)[] abas = [("Espaço", "Espaco"), ("Limpeza", "Limpeza"), ("Rede", "Rede")];
        Assert.Equal([("Limpeza", "Limpeza"), ("Espaço", "Espaco")],
                     AbasCitadas.De("Aba **Limpeza**: apagar. Depois, aba Espaço. A rede vai bem.", abas));
    }
}

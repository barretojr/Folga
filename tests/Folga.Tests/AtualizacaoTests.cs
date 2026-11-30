using System.Net;
using System.Security.Cryptography;
using System.Text;
using Folga.Core;

namespace Folga.Tests;

public class AtualizacaoTests
{
    private const string Base = "https://github.com/barretojr/Folga/releases/download/v0.7.0/";

    private static string Release(string tag, string baseDosArquivos = Base) => $$"""
        {"tag_name":"{{tag}}","assets":[
          {"name":"Folga-0.7.0-instalador.exe","browser_download_url":"{{baseDosArquivos}}Folga-0.7.0-instalador.exe"},
          {"name":"Folga-0.7.0-portatil.exe","browser_download_url":"{{baseDosArquivos}}Folga-0.7.0-portatil.exe"},
          {"name":"SHA256SUMS.txt","browser_download_url":"{{baseDosArquivos}}SHA256SUMS.txt"}]}
        """;

    [Fact]
    public void SoAvisaDeVersaoMaisNova()
    {
        var nova = Atualizacao.Interpretar(Release("v0.7.0"), new Version(0, 6, 0));
        Assert.Equal(new Version(0, 7, 0), nova!.Versao);
        Assert.Equal(Base + "Folga-0.7.0-instalador.exe", nova.Instalador);
        Assert.Null(Atualizacao.Interpretar(Release("v0.7.0"), new Version(0, 7, 0)));
        Assert.Null(Atualizacao.Interpretar(Release("v0.7.0"), new Version(0, 10, 0)));
        Assert.Null(Atualizacao.Interpretar(Release("teste"), new Version(0, 1, 0)));
    }

    [Fact]
    public void RecusaArquivoDeForaDoRepositorio()
    {
        var nova = Atualizacao.Interpretar(Release("v0.7.0", "https://exemplo.invalid/"), new Version(0, 6, 0));
        Assert.Null(nova!.Instalador);
        Assert.Null(nova.Portatil);
        Assert.Null(nova.Somas);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SoEntregaOQueConfereComOHash(bool confere)
    {
        using var caixa = new Caixa();
        byte[] conteudo = Encoding.UTF8.GetBytes("programa novo");
        string hash = Convert.ToHexString(SHA256.HashData(confere ? conteudo : [1, 2, 3])).ToLowerInvariant();
        using var cliente = Atualizacao.Cliente(new Falso(u =>
            u.EndsWith("SHA256SUMS.txt") ? Encoding.UTF8.GetBytes($"{hash}  Folga-0.7.0-portatil.exe\r\n") : conteudo));
        string destino = Path.Combine(caixa.Pastas.Temp, "novo.exe");
        Directory.CreateDirectory(caixa.Pastas.Temp);

        var baixar = () => Atualizacao.Baixar(cliente, Base + "Folga-0.7.0-portatil.exe", Base + "SHA256SUMS.txt", destino);

        if (confere) await baixar();
        else await Assert.ThrowsAsync<InvalidDataException>(baixar);
        Assert.Equal(confere, File.Exists(destino));
    }

    [Fact]
    public void TrocaOProgramaGuardandoOAntigo()
    {
        using var caixa = new Caixa();
        Directory.CreateDirectory(caixa.Pastas.Temp);
        string exe = Path.Combine(caixa.Pastas.Temp, "Folga.exe"), novo = exe + ".novo";
        File.WriteAllText(exe, "velho");
        File.WriteAllText(novo, "novo");

        Atualizacao.Trocar(exe, novo);

        Assert.Equal("novo", File.ReadAllText(exe));
        Assert.Equal("velho", File.ReadAllText(exe + ".antigo"));
    }

    private sealed class Falso(Func<string, byte[]> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage pedido, CancellationToken ct) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(responder(pedido.RequestUri!.AbsoluteUri)),
            });
    }
}

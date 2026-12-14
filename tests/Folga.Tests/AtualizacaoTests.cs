using System.Net;
using System.Security.Cryptography;
using System.Text;
using Folga.Core;

namespace Folga.Tests;

public class AtualizacaoTests
{
    private const string Base = "https://github.com/barretojr/Folga/releases/download/v0.7.0/";

    private static string Release(string tag, string baseDosArquivos = Base, bool prerelease = false, bool draft = false) => $$"""
        {"tag_name":"{{tag}}","prerelease":{{prerelease.ToString().ToLowerInvariant()}},"draft":{{draft.ToString().ToLowerInvariant()}},"assets":[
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
    public void AceitaPreReleaseAntesDa1_0_0EIgnoraRascunhos()
    {
        string lista = "[" +
            Release("v0.8.0", prerelease: true, draft: true) + "," +
            Release("v0.7.0", prerelease: true) + "," +
            Release("v0.4.0", prerelease: true) +
            "]";
        var nova = Atualizacao.Interpretar(lista, new Version(0, 4, 0));
        Assert.Equal(new Version(0, 7, 0), nova!.Versao);
        Assert.Null(Atualizacao.Interpretar(lista, new Version(1, 0, 0)));
        Assert.Null(Atualizacao.Interpretar("[" + Release("v1.1.0", prerelease: true) + "]", new Version(1, 0, 0)));
        Assert.Equal(new Version(1, 0, 0), Atualizacao.Interpretar("[" + Release("v1.0.0", prerelease: false) + "]", new Version(0, 7, 0))!.Versao);
    }

    [Fact]
    public void SoQuemPedeRecebeVersaoDeTesteDepoisDa1_0_0()
    {
        string lista = "[" + Release("v1.0.3", prerelease: true) + "]";

        Assert.Null(Atualizacao.Interpretar(lista, new Version(1, 0, 2)));
        Assert.Equal(new Version(1, 0, 3), Atualizacao.Interpretar(lista, new Version(1, 0, 2), testes: true)!.Versao);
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
    public async Task ReaproveitaARespostaQuandoOGitHubDizQueNadaMudou()
    {
        var marcas = new List<string?>();
        using var cliente = Atualizacao.Cliente(new ComMarca(marcas, "[" + Release("v0.7.0") + "]"));
        var consulta = new Atualizacao.Consulta();

        var primeira = await consulta.Procurar(cliente, new Version(0, 6, 0));
        var segunda = await consulta.Procurar(cliente, new Version(0, 6, 0));

        Assert.Equal(primeira, segunda);
        Assert.Equal([null, "\"abc\""], marcas);
    }

    [Theory]
    [InlineData("3.0.0", "3.1.0", "3.2.0", true)]
    [InlineData("3.0.0", "3.1.0", "3.1.0", true)]
    [InlineData("3.1.0", "3.1.0", "3.2.0", false)] // já cumpre a mínima
    [InlineData("3.0.0", null, "3.2.0", false)]    // servidor não desativou nada
    [InlineData("3.0.0", "3.1.0", null, false)]    // não há para onde ir: não trava
    [InlineData("3.0.0", "9.0.0", "3.2.0", false)] // mínima que ninguém publicou
    public void SoTravaVersaoDesativadaQueTemSubstituta(string atual, string? minima, string? disponivel, bool trava)
    {
        static Version? V(string? t) => t == null ? null : Version.Parse(t);
        Assert.Equal(trava, Atualizacao.Obrigatoria(V(atual)!, V(minima), V(disponivel)));
    }

    [Fact]
    public void InstalacaoQueFalhouETentadaDeNovoMaisTarde()
    {
        var agora = new DateTime(2026, 12, 1, 12, 0, 0);
        var nova = new Version(3, 2, 0);
        Assert.True(Atualizacao.PodeTentar("", null, nova, agora, obrigatoria: false));
        Assert.False(Atualizacao.PodeTentar("3.2.0", agora.AddMinutes(-30), nova, agora, obrigatoria: true));
        Assert.True(Atualizacao.PodeTentar("3.2.0", agora.AddHours(-1), nova, agora, obrigatoria: true));
        Assert.False(Atualizacao.PodeTentar("3.2.0", agora.AddHours(-1), nova, agora, obrigatoria: false));
        Assert.True(Atualizacao.PodeTentar("3.2.0", agora.AddHours(-24), nova, agora, obrigatoria: false));
    }

    [Theory]
    [InlineData(true, 200, 100, 0, 120, true)]
    [InlineData(false, 200, 100, 0, 120, false)] // desligou
    [InlineData(true, 100, 100, 0, 120, false)]  // já ouviu
    [InlineData(true, 0, 0, 0, 120, false)]      // nunca apertaram
    [InlineData(true, 200, 100, 61, 120, false)] // velho demais
    [InlineData(true, 200, 100, 0, 9, false)]    // tocou há menos de 10 s
    [InlineData(true, 200, 100, 0, 10, true)]
    public void SomNaoTocaParaQuemDesligouNemRepete(bool ligada, long toque, long ouvido, int idade, int desdeOUltimo, bool toca)
    {
        var agora = new DateTime(2026, 12, 1, 12, 0, 0);
        Assert.Equal(toca, Brincadeira.DeveTocar(ligada, toque, ouvido, TimeSpan.FromSeconds(idade), agora.AddSeconds(-desdeOUltimo), agora));
        Assert.True(new Config().SomDeBrincadeira);
    }

    [Fact]
    public void SomEUmWavInteiroECurto()
    {
        var wav = Brincadeira.Som();
        Assert.Equal("RIFF", System.Text.Encoding.ASCII.GetString(wav, 0, 4));
        Assert.Equal(wav.Length - 8, BitConverter.ToInt32(wav, 4));
        Assert.Equal(wav.Length - 44, BitConverter.ToInt32(wav, 40));
        Assert.True((wav.Length - 44) / (22050 * 2.0) < 2);
    }

    [Fact]
    public void SomDeForaEConferidoEAbaixado()
    {
        static byte[] Wav(short amostra, int quantas, short bits = 16)
        {
            using var m = new MemoryStream();
            using (var w = new BinaryWriter(m))
            {
                w.Write("RIFF"u8); w.Write(48 + quantas * 2); w.Write("WAVE"u8);
                w.Write("LIST"u8); w.Write(4); w.Write("INFO"u8); // bloco extra, comum em arquivo de verdade
                w.Write("fmt "u8); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(8000); w.Write(16000); w.Write((short)2); w.Write(bits);
                w.Write("data"u8); w.Write(quantas * 2);
                for (int i = 0; i < quantas; i++) w.Write(amostra);
            }
            return m.ToArray();
        }

        var alto = Brincadeira.Preparar(Wav(32000, 100))!;
        Assert.Equal(44 + 200, alto.Length); // sai só cabeçalho e amostras
        Assert.Equal(9000, BitConverter.ToInt16(alto, 44));
        Assert.Equal(1000, BitConverter.ToInt16(Brincadeira.Preparar(Wav(1000, 100))!, 44));
        Assert.Null(Brincadeira.Preparar(Wav(1, 8000 * 6)));   // mais de 5 s
        Assert.Null(Brincadeira.Preparar(Wav(1, 100, bits: 8)));
        Assert.Null(Brincadeira.Preparar(Wav(1, 100)[..60]));  // cortado
        Assert.Null(Brincadeira.Preparar(new byte[100]));
    }

    [Fact]
    public void ProcuraQuandoPassaOIntervalo()
    {
        var agora = new DateTime(2026, 12, 1, 12, 0, 0);
        var hora = TimeSpan.FromHours(1);

        Assert.True(Atualizacao.HoraDeProcurar(null, agora, hora));
        Assert.False(Atualizacao.HoraDeProcurar(agora.AddMinutes(-59), agora, hora));
        Assert.True(Atualizacao.HoraDeProcurar(agora.AddMinutes(-60), agora, hora));
        Assert.True(Atualizacao.HoraDeProcurar(agora.AddMinutes(5), agora, hora));
    }

    private sealed class ComMarca(List<string?> marcas, string corpo) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage pedido, CancellationToken ct)
        {
            string? marca = pedido.Headers.TryGetValues("If-None-Match", out var v) ? v.Single() : null;
            marcas.Add(marca);
            if (marca != null) return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotModified));
            var resposta = new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(corpo) };
            resposta.Headers.ETag = new System.Net.Http.Headers.EntityTagHeaderValue("\"abc\"");
            return Task.FromResult(resposta);
        }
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

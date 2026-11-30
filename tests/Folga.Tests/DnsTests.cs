using System.Net;
using System.Net.Sockets;
using Folga.Core;

namespace Folga.Tests;

public class DnsTests
{
    private static readonly ProvedorDns Cloudflare = ProvedoresDeDns.Todos.Single(p => p.Nome == "Cloudflare");

    [Fact]
    public void EnderecosSaoValidosESemRepeticao()
    {
        var todos = ProvedoresDeDns.Todos.SelectMany(p => p.Enderecos).ToList();

        Assert.All(todos, e => Assert.True(IPAddress.TryParse(e, out _), e));
        Assert.Equal(todos.Count, todos.Distinct().Count());
        Assert.All(ProvedoresDeDns.Todos, p => Assert.Equal((2, 2), (p.Ipv4.Length, p.Ipv6.Length)));
        Assert.Equal("Cloudflare", ProvedoresDeDns.Nomear(["1.1.1.1"]));
        Assert.Equal("192.168.0.1", ProvedoresDeDns.Nomear(["192.168.0.1"]));
    }

    [Fact]
    public void VoltaAoQueEraAntesDaPrimeiraTroca()
    {
        using var c = new Caixa();
        string arquivo = Path.Combine(c.Raiz, "dns.json");
        var fixos = new[] { "192.168.0.1" };
        var scripts = new List<string>();
        var troca = new TrocaDeDns(arquivo, () => [new("{a}", "Ethernet", 7, fixos, fixos), new("{b}", "Wi-Fi", 9, [], [])],
                                   s => { scripts.Add(s); return true; });

        Assert.False(troca.PodeDesfazer);
        Assert.True(troca.Aplicar(Cloudflare));
        fixos = ["1.1.1.1"];
        Assert.True(troca.Aplicar(ProvedoresDeDns.Todos[0]));
        Assert.True(troca.PodeDesfazer);
        Assert.Contains("-InterfaceIndex 7 -ServerAddresses '1.1.1.1','1.0.0.1','2606:4700:4700::1111','2606:4700:4700::1001'", scripts[0]);

        Assert.True(troca.Desfazer());
        var volta = scripts[^1].Split('\n');
        Assert.Contains("Set-DnsClientServerAddress -InterfaceIndex 7 -ResetServerAddresses", volta);
        Assert.Contains("Set-DnsClientServerAddress -InterfaceIndex 7 -ServerAddresses '192.168.0.1'", volta);
        Assert.Contains("Set-DnsClientServerAddress -InterfaceIndex 9 -ResetServerAddresses", volta);
        Assert.DoesNotContain(volta, l => l.Contains("-InterfaceIndex 9 -ServerAddresses"));
        Assert.False(troca.PodeDesfazer);
    }

    [Fact]
    public void ArquivoAdulteradoNaoViraComandoEFalhaMantemACopia()
    {
        using var c = new Caixa();
        string arquivo = Path.Combine(c.Raiz, "dns.json");
        File.WriteAllText(arquivo, """[{"Id":"{a}","Fixos":["1.1.1.1'; Remove-Item C:\\ #","8.8.8.8"]}]""");
        string script = "";
        var troca = new TrocaDeDns(arquivo, () => [new("{a}", "Ethernet", 7, [], [])], s => { script = s; return false; });

        Assert.False(troca.Desfazer());
        Assert.DoesNotContain("Remove-Item", script);
        Assert.Contains("'8.8.8.8'", script);
        Assert.True(troca.PodeDesfazer);
    }

    [Fact]
    public async Task MedeOTempoDeRespostaDeUmServidor()
    {
        using var servidor = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        int porta = ((IPEndPoint)servidor.Client.LocalEndPoint!).Port;
        var respondendo = Task.Run(async () =>
        {
            for (int i = 0; i < 5; i++)
            {
                var pedido = await servidor.ReceiveAsync();
                var resposta = pedido.Buffer.ToArray();
                resposta[2] = 0x81;
                resposta[3] = 0x80;
                await servidor.SendAsync(resposta, pedido.RemoteEndPoint);
            }
        });

        Assert.NotNull(await TrocaDeDns.MedirMs("127.0.0.1", porta));
        await respondendo.WaitAsync(TimeSpan.FromSeconds(10));
        var pergunta = TrocaDeDns.Pergunta(0x1234, "ab.cd");
        Assert.Equal([0x12, 0x34, 1, 0, 0, 1, 0, 0, 0, 0, 0, 0, 2, (byte)'a', (byte)'b', 2, (byte)'c', (byte)'d', 0, 0, 1, 0, 1], pergunta);
    }
}

using Folga.Core;

namespace Folga.Tests;

public class PecasEPlacaTests
{
    [Fact]
    public void TabelaTrazNotasDeCadaPeca()
    {
        var c = Calculadora.Catalogo;

        Assert.Equal("12/2026", c.Atualizado);
        Assert.All(c.Processadores, p => Assert.True(p.Single > 0, p.Nome));
        Assert.All(c.Processadores.Where(p => p.Indice >= 100), p => Assert.True(p.Multi > 0, p.Nome));
        Assert.All(c.Placas, p => Assert.True(p.Tflops > 0, p.Nome));
        Assert.All(c.Placas.Where(p => p.Nome != "RX 570"), p => Assert.True(p.G3d > 0, p.Nome));
    }

    [Theory]
    [InlineData("AMD Ryzen 7 9850X3D 8-Core Processor", "Ryzen 7 9850X3D")]
    [InlineData("Intel(R) Core(TM) Ultra 7 270K Plus", "Core Ultra 7 270K Plus")]
    [InlineData("AMD Ryzen 5 9500F 6-Core Processor", "Ryzen 5 9500F")]
    [InlineData("13th Gen Intel(R) Core(TM) i5-13500", "Core i5-13500")]
    public void ReconheceProcessadoresNovos(string windows, string esperado) =>
        Assert.Equal(esperado, Calculadora.AcharProcessador(windows)?.Nome);

    [Fact]
    public void PlacasDeCadaVersaoDeMemoriaTemNomeProprio()
    {
        var nomes = Calculadora.Catalogo.Placas.Select(p => p.Nome).ToList();

        Assert.Contains("RTX 5060 Ti 8 GB", nomes);
        Assert.Contains("RX 9060 XT 16 GB", nomes);
        Assert.Contains("RX 9050", nomes);
        Assert.Equal(8, Calculadora.Catalogo.Placas.First(p => p.Nome == "RTX 5060 Ti 8 GB").Vram);
    }

    [Fact]
    public void TflopsSaiDeNucleosVezesClock()
    {
        Assert.Equal(12.7, Calculadora.AcharPlaca("RTX 3060")!.Tflops, 1);
        Assert.Equal(48.7, Calculadora.AcharPlaca("RX 9070 XT")!.Tflops, 1);
    }

    [Fact]
    public void CombinacaoSoTrazParesEquilibrados()
    {
        var cpu = Calculadora.AcharProcessador("Ryzen 5 3600")!;
        var placas = Calculadora.PlacasParaProcessador(cpu, 1.0);
        var gpu = Calculadora.AcharPlaca("RTX 3060")!;
        var processadores = Calculadora.ProcessadoresParaPlaca(gpu, 1.0);

        Assert.NotEmpty(placas);
        Assert.All(placas, p => Assert.InRange(p.Indice / (double)cpu.Indice, Calculadora.Minimo, Calculadora.Maximo));
        Assert.Equal(placas.OrderByDescending(p => p.Indice), placas);
        Assert.NotEmpty(processadores);
        Assert.All(processadores, p => Assert.InRange(gpu.Indice / (double)p.Indice, Calculadora.Minimo, Calculadora.Maximo));
        Assert.Equal(processadores.OrderBy(p => p.Indice), processadores);
        Assert.DoesNotContain(Calculadora.PlacasParaProcessador(Calculadora.AcharProcessador("Ryzen 3 1200")!, 1.0), p => p.Indice > 60);
    }

    [Fact]
    public void AproveitamentoDaPlacaNuncaPassaDe100PorCento()
    {
        Assert.Equal(1.0, Calculadora.Aproveitamento(200, 100, 1.0));
        Assert.Equal(0.5, Calculadora.Aproveitamento(100, 200, 1.0), 3);
        Assert.Equal(1.0, Calculadora.Aproveitamento(100, 200, 0.43), 3);
    }

    [Fact]
    public void PedidoParaIaTrazAsPecasEOsCandidatosSemOutrosDadosDoPc()
    {
        var cpu = Calculadora.AcharProcessador("Ryzen 5 3600")!;
        var gpu = Calculadora.AcharPlaca("RTX 3060")!;
        string extra = Calculadora.PedidoParaIa(cpu, gpu, 16, 12, 1080, 1.0);
        string relatorio = RelatorioParaIa.Montar(new RetratoDoPc { Processador = "Ryzen 5 3600" }, RelatorioParaIa.FocoDe(RelatorioParaIa.FocoPecas));

        Assert.Contains("Ryzen 5 3600", extra);
        Assert.Contains("RTX 3060", extra);
        Assert.Contains("TFLOPS", extra);
        Assert.Contains("Melhor combinação", relatorio);
        Assert.DoesNotContain("## Problemas", relatorio);
        Assert.DoesNotContain(RelatorioParaIa.Focos, f => f.Id == RelatorioParaIa.FocoPecas);
    }

    private const string Placa =
        """
        [
          {"Adaptador":"Ethernet","Velocidade":1000000000,"Palavra":"*EEE","Nome":"Energy Efficient Ethernet","Valor":"1","Validos":["0","1"]},
          {"Adaptador":"Ethernet","Velocidade":1000000000,"Palavra":"*LsoV2IPv4","Nome":"Large Send Offload v2 (IPv4)","Valor":"0","Validos":["0","1"]},
          {"Adaptador":"Ethernet","Velocidade":1000000000,"Palavra":"GigaLite","Nome":"Gigabit Lite","Valor":"1","Validos":["0","1"]},
          {"Adaptador":"Ethernet","Velocidade":1000000000,"Palavra":"*SpeedDuplex","Nome":"Speed & Duplex","Valor":"0","Validos":["0","2","4","6"]},
          {"Adaptador":"Ethernet","Velocidade":1000000000,"Palavra":"*FlowControl","Nome":"Flow Control","Valor":"3","Validos":["0","1","2","3"]}
        ]
        """;

    private sealed class PowerShellFalso(string leitura)
    {
        public List<string> Scripts { get; } = [];

        public (int, string) Rodar(string script)
        {
            Scripts.Add(script);
            return (0, script.Contains("Get-NetAdapter -Physical") ? leitura : "");
        }
    }

    private static string Arquivo() => Path.Combine(Path.GetTempPath(), $"folga-placa-{Guid.NewGuid():N}.json");

    private static AjusteDePlaca Ajuste(string id) => AjustesDaPlaca.Todos.First(a => a.Id == id);

    [Fact]
    public void SoOferecePropriedadesQueODriverTem()
    {
        var ps = new PowerShellFalso(Placa);
        var placa = new AjustesDaPlaca(Arquivo(), ps.Rodar);
        var lidas = placa.Ler();

        Assert.Equal(EstadoDoAjuste.NaoAplicado, placa.Estado(Ajuste("eee"), lidas));
        Assert.Equal(EstadoDoAjuste.Aplicado, placa.Estado(Ajuste("lso"), lidas));
        Assert.Equal(EstadoDoAjuste.Indisponivel, placa.Estado(Ajuste("verde"), lidas));
        Assert.Equal(EstadoDoAjuste.NaoAplicado, placa.Estado(Ajuste("velocidade"), lidas));
    }

    [Fact]
    public void VelocidadeSoTravaEmUmGigabit()
    {
        var placa = new AjustesDaPlaca(Arquivo(), new PowerShellFalso(Placa.Replace("1000000000", "100000000")).Rodar);

        Assert.Equal(EstadoDoAjuste.Indisponivel, placa.Estado(Ajuste("velocidade"), placa.Ler()));
    }

    [Fact]
    public void AplicaGuardaOValorOriginalEDesfaz()
    {
        string arquivo = Arquivo();
        var ps = new PowerShellFalso(Placa);
        var placa = new AjustesDaPlaca(arquivo, ps.Rodar);

        Assert.True(placa.Aplicar(Ajuste("eee")));
        string comando = ps.Scripts.Last();
        Assert.Contains("-RegistryKeyword '*EEE' -RegistryValue '0' -NoRestart", comando);
        Assert.Contains("Restart-NetAdapter -Name 'Ethernet'", comando);
        Assert.True(placa.PodeDesfazer);

        Assert.True(placa.Aplicar(Ajuste("velocidade")));
        Assert.Contains("-RegistryKeyword '*SpeedDuplex' -RegistryValue '6'", ps.Scripts.Last());

        Assert.False(placa.Aplicar(Ajuste("lso")));

        var depois = new PowerShellFalso(Placa.Replace("\"Nome\":\"Energy Efficient Ethernet\",\"Valor\":\"1\"", "\"Nome\":\"Energy Efficient Ethernet\",\"Valor\":\"0\""));
        var desfaz = new AjustesDaPlaca(arquivo, depois.Rodar);
        Assert.True(desfaz.Desfazer(Ajuste("eee")));
        Assert.Contains("-RegistryKeyword '*EEE' -RegistryValue '1'", depois.Scripts.Last());
        File.Delete(arquivo);
    }

    [Fact]
    public void DesligarSemValorGuardadoNaoMexe()
    {
        var ps = new PowerShellFalso(Placa);
        var placa = new AjustesDaPlaca(Arquivo(), ps.Rodar);

        Assert.False(placa.Desfazer(Ajuste("lso")));
        Assert.DoesNotContain(ps.Scripts, s => s.Contains("Set-NetAdapterAdvancedProperty"));
    }

    [Fact]
    public void ComandoRecusaPalavraOuValorEstranho()
    {
        Assert.Throws<ArgumentException>(() => AjustesDaPlaca.Comandos([("Ethernet", "*EEE'; calc; '", "0")]));
        Assert.Throws<ArgumentException>(() => AjustesDaPlaca.Comandos([("Ethernet", "*EEE", "0; calc")]));
        Assert.Contains("'Minha ''rede'''", AjustesDaPlaca.Comandos([("Minha 'rede'", "*EEE", "0")]));
    }

    [Fact]
    public void SaidaSemJsonNaoQuebra()
    {
        Assert.Empty(AjustesDaPlaca.Interpretar(""));
        Assert.Empty(AjustesDaPlaca.Interpretar("erro qualquer"));
        Assert.Empty(AjustesDaPlaca.Interpretar("[ {"));
    }
}

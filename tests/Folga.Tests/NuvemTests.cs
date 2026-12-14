using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Folga.Core;

namespace Folga.Tests;

public class NuvemTests
{
    private sealed class Falso(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage pedido, CancellationToken ct) => Task.FromResult(responder(pedido));
    }

    private sealed class NuvemDeMentira : IContaNaNuvem
    {
        public PerfilDoPc? Perfil;
        public bool SessaoVenceu;
        public readonly List<(string Token, bool ApagarConta)> Saidas = [];

        public Task<Conta?> TrocarCodigo(string codigo, string? verificador, CancellationToken ct = default) =>
            Task.FromResult(codigo == "bom" ? new Conta("chave", "Jogador") : null);
        public Task SalvarPerfil(Conta conta, PerfilDoPc perfil, CancellationToken ct = default) { Perfil = perfil; return Task.CompletedTask; }
        public Task<PerfilDoPc?> BaixarPerfil(Conta conta, CancellationToken ct = default) => SessaoVenceu
            ? throw new HttpRequestException("não", null, HttpStatusCode.Unauthorized)
            : Task.FromResult(Perfil);
        public Task Sair(Conta conta, bool apagarConta, CancellationToken ct = default) { Saidas.Add((conta.Token, apagarConta)); return Task.CompletedTask; }
    }

    private sealed class CofreDeMentira : ICofreDaConta
    {
        public Conta? Guardada;
        public Conta? Ler() => Guardada;
        public void Guardar(Conta conta) => Guardada = conta;
        public void Esquecer() => Guardada = null;
    }

    private sealed class OtimizadorDeMentira : IOtimizador
    {
        public readonly HashSet<string> Ligadas = [];
        public bool Ligada(Otimizacao o) => Ligadas.Contains(o.Id);
        public void Aplicar(Otimizacao o) => Ligadas.Add(o.Id);
    }

    private sealed class SemLogin : ILoginNaNuvem
    {
        public Task<Conta> Entrar(CancellationToken ct) => throw new NotSupportedException();
    }

    private static HttpClient Respondendo(HttpStatusCode status, string json = "") =>
        new(new Falso(_ => new HttpResponseMessage(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") }));

    private static readonly Uri Servidor = new("https://exemplo.invalid");
    private static readonly string Codigo = new('c', 43);

    [Theory]
    [InlineData("", true)] // vazio usa o endereço padrão
    [InlineData("http://exemplo.com", false)]
    [InlineData("https://exemplo.com", true)]
    [InlineData("http://127.0.0.1:5000", true)]
    public void So_fala_com_https(string endereco, bool vale) =>
        Assert.Equal(vale, EnderecoDaNuvem.De(new Config { ServidorDaNuvem = endereco }) != null);

    [Fact]
    public async Task Servidor_fora_ou_sem_versao_liberada_nao_segura_a_atualizacao()
    {
        Task<Liberacao?> Perguntar(HttpClient c) => new ServidorDaNuvem(c, Servidor).VersaoLiberada(testes: false);
        Assert.Null(await Perguntar(Respondendo(HttpStatusCode.NoContent)));
        Assert.Null(await Perguntar(Respondendo(HttpStatusCode.BadGateway)));
        Assert.Null(await Perguntar(new HttpClient(new Falso(_ => throw new HttpRequestException()))));
        Assert.Equal(new Liberacao(new Version(2, 3, 0)), await Perguntar(Respondendo(HttpStatusCode.OK, """{"versao":"2.3.0","minima":null}""")));
        Assert.Equal(new Liberacao(new Version(2, 3, 0), new Version(2, 1, 0), "novo"),
            await Perguntar(Respondendo(HttpStatusCode.OK, """{"versao":"2.3.0","minima":"2.1.0","notas":"novo"}""")));
        var comToque = await Perguntar(Respondendo(HttpStatusCode.OK, """{"versao":"2.3.0","toque":1765000000000}"""));
        Assert.Equal(1765000000000, comToque!.Toque);
        Assert.True(comToque.IdadeDoToque > TimeSpan.FromMinutes(30)); // um toque antigo não toca

        // O som só vale se for o do hash pedido.
        string hash = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData("som"u8));
        Task<byte[]?> Baixar(string corpo, string pedido) => new ServidorDaNuvem(Respondendo(HttpStatusCode.OK, corpo), Servidor).Som(pedido);
        Assert.Equal("som"u8.ToArray(), await Baixar("som", hash));
        Assert.Null(await Baixar("outro", hash));
        Assert.Null(await Baixar("som", "../v1/pecas"));
    }

    [Fact]
    public async Task Sinais_ao_vivo_chegam_na_ordem_e_o_resto_e_ignorado()
    {
        const string fluxo = ": oi\n\ndata: som 123\n\n: vivo\n\ndata: som 124 abc\n\ndata: apagar tudo\n\ndata: som x\n\ndata: versao\n\ndata: aviso\n\n";
        var chegaram = new List<Sinal>();
        var servidor = new ServidorDaNuvem(Respondendo(HttpStatusCode.OK, fluxo), Servidor);
        Assert.True(await servidor.Ouvir(s => { chegaram.Add(s); return Task.CompletedTask; }, () => true));
        Assert.Equal([new("som", 123), new("som", 124, "abc"), new("versao"), new("aviso")], chegaram);

        Assert.False(await new ServidorDaNuvem(Respondendo(HttpStatusCode.NotFound), Servidor).Ouvir(_ => Task.CompletedTask, () => true));
        Assert.Equal(TimeSpan.FromSeconds(5), Sinal.Espera(1, 0));
        Assert.Equal(TimeSpan.FromSeconds(20), Sinal.Espera(3, 0));
        Assert.Equal(TimeSpan.FromSeconds(450), Sinal.Espera(99, 1));
    }

    [Fact]
    public void Nada_acima_da_versao_liberada_e_oferecido()
    {
        const string releases = """[{"tag_name":"v2.4.0","assets":[]},{"tag_name":"v2.3.0","assets":[]}]""";
        Assert.Equal(new Version(2, 3, 0), Atualizacao.Interpretar(releases, new Version(2, 2, 0), teto: new Version(2, 3, 0))!.Versao);
        Assert.Null(Atualizacao.Interpretar(releases, new Version(2, 2, 0), teto: new Version(2, 2, 0)));
        Assert.Equal(new Version(2, 4, 0), Atualizacao.Interpretar(releases, new Version(2, 2, 0))!.Versao);
    }

    [Fact]
    public void Aviso_so_para_quem_serve_e_uma_vez()
    {
        Aviso[] avisos =
        [
            new("visto", "t", "x"), new("outra-placa", "t", "x", GpuContem: "Radeon"), new("pouca-ram", "t", "x", RamGbMaximo: 8),
            new("desconhecida", "t", "x", Otimizacao: "apagar-tudo"), new("serve", "t", "x", Otimizacao: "modo-jogo", GpuContem: "rtx"),
        ];
        Assert.Equal("serve", EscolhaDeAviso.Escolher(avisos, ["visto"], "NVIDIA GeForce RTX 3060", 16, _ => false)!.Id);
        Assert.Null(EscolhaDeAviso.Escolher(avisos, ["visto"], "NVIDIA GeForce RTX 3060", 16, _ => true));
    }

    [Fact]
    public void Perfil_estranho_nao_entra_na_configuracao()
    {
        var config = new Config();
        new PerfilDoPc
        {
            Otimizacoes = ["modo-jogo", "formatar-disco"],
            Atalhos = new() { ["painel"] = "Ctrl+Alt+P", ["grupo"] = "A" },
            ItensDoOverlay = ["inventado"],
            OpacidadeDoOverlay = 999,
            BlocosDoPainel = [new() { Medida = "nao-existe" }, new() { Medida = "ram" }],
        }.AplicarPreferencias(config);

        Assert.Equal(("Ctrl+Alt+P", "Ctrl+Alt+F10"), (config.AtalhoPainel, config.AtalhoGrupo));
        Assert.Equal(Overlay.Padrao(), config.ItensDoOverlay);
        Assert.Equal(85, config.OpacidadeDoOverlay);
        Assert.Equal("ram", Assert.Single(config.BlocosDoPainel).Medida);
        Assert.Equal(["modo-jogo"], new PerfilDoPc { Otimizacoes = ["modo-jogo", "formatar-disco"] }.OtimizacoesConhecidas().Select(o => o.Id));
    }

    [Theory]
    [InlineData("folga://entrar/{0}", true)]
    [InlineData("FOLGA://entrar/{0}/", true)]
    [InlineData("folga://entrar/{0}\n", false)]
    [InlineData("folga://entrar/{0}?servidor=https://mau", false)]
    [InlineData("folga://apagar/{0}", false)]
    [InlineData("--ia", false)]
    public void Link_so_aceita_um_codigo(string molde, bool vale) =>
        Assert.Equal(vale ? Codigo : null, LinkDoApp.Codigo(string.Format(molde, Codigo)));

    [Fact]
    public void Codigo_deixado_para_o_app_aberto_e_retirado_uma_vez()
    {
        using var caixa = new Caixa();
        string arquivo = Path.Combine(caixa.Raiz, "link.txt");
        LinkDoApp.Deixar(Codigo, arquivo);
        Assert.Equal(Codigo, LinkDoApp.Retirar(arquivo));
        Assert.Null(LinkDoApp.Retirar(arquivo));

        LinkDoApp.Deixar(Codigo, arquivo);
        File.SetLastWriteTimeUtc(arquivo, DateTime.UtcNow.AddMinutes(-3));
        Assert.Null(LinkDoApp.Retirar(arquivo));
    }

    [Fact]
    public async Task Link_so_conecta_se_a_pessoa_confirmar()
    {
        var (nuvem, cofre) = (new NuvemDeMentira(), new CofreDeMentira());
        var servico = new ServicoDeConta(nuvem, new SemLogin(), cofre, new OtimizadorDeMentira());

        Assert.Equal(EntradaPeloLink.Vencida, await servico.EntrarPeloLink("velho", _ => true));
        Assert.Equal(EntradaPeloLink.Recusada, await servico.EntrarPeloLink("bom", _ => false));
        Assert.Null(cofre.Guardada);
        Assert.Equal(("chave", false), Assert.Single(nuvem.Saidas));
        Assert.Equal(EntradaPeloLink.Entrou, await servico.EntrarPeloLink("bom", nome => nome == "Jogador"));
        Assert.Equal("chave", cofre.Guardada!.Token);
    }

    [Fact]
    public async Task Aplicar_mostra_o_plano_e_so_liga_o_que_falta_e_pode()
    {
        var nuvem = new NuvemDeMentira();
        var (outroPc, estePc) = (new OtimizadorDeMentira(), new OtimizadorDeMentira());
        var cofre = new CofreDeMentira { Guardada = new Conta("chave", "Jogador") };
        var comAdmin = Otimizador.Todas.First(o => o.PrecisaAdmin);
        var semAdmin = Otimizador.Todas.Where(o => !o.PrecisaAdmin).Take(2).ToList();
        foreach (var o in semAdmin.Append(comAdmin)) outroPc.Aplicar(o);
        estePc.Aplicar(semAdmin[0]);

        Assert.Equal(3, await new ServicoDeConta(nuvem, new SemLogin(), cofre, outroPc).Salvar(new Config()));
        var servico = new ServicoDeConta(nuvem, new SemLogin(), cofre, estePc);
        var plano = (await servico.Preparar(administrador: false))!;
        Assert.Equal((semAdmin[1].Id, 1), (Assert.Single(plano.Ligar).Id, plano.PrecisamDeAdministrador));
        Assert.False(estePc.Ligada(semAdmin[1]));
        Assert.Empty(await servico.Aplicar(plano, new Config()));
        Assert.True(estePc.Ligada(semAdmin[1]));

        nuvem.SessaoVenceu = true;
        await Assert.ThrowsAsync<SessaoEncerradaException>(() => servico.Preparar(administrador: false));
        Assert.Null(cofre.Guardada);
    }

    [Fact]
    public async Task Login_volta_pelo_computador_e_a_sessao_fica_cifrada()
    {
        string enviado = "", desafio = "";
        var http = new HttpClient(new Falso(p =>
        {
            enviado = p.Content!.ReadAsStringAsync().Result;
            return new HttpResponseMessage { Content = new StringContent("""{"token":"segredo-da-sessao","nome":"Jogador"}""", Encoding.UTF8, "application/json") };
        }));
        using var prazo = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var login = new LoginPeloNavegador(Servidor, new ServidorDaNuvem(http, Servidor), endereco =>
        {
            var partes = Regex.Match(endereco.AbsolutePath, @"^/entrar/(\d+)/([A-Za-z0-9_-]{43})$");
            desafio = partes.Groups[2].Value;
            _ = Task.Run(async () =>
            {
                using var navegador = new HttpClient();
                await navegador.GetAsync($"http://127.0.0.1:{partes.Groups[1].Value}/favicon.ico");
                await navegador.GetAsync($"http://127.0.0.1:{partes.Groups[1].Value}/volta/{Codigo}");
            });
        });

        var conta = await login.Entrar(prazo.Token);

        Assert.Equal("Jogador", conta.Nome);
        Assert.Contains(Codigo, enviado);
        Assert.NotEmpty(desafio);
        Assert.DoesNotContain(desafio, enviado);

        using var caixa = new Caixa();
        var cofre = new CofreDaConta(Path.Combine(caixa.Raiz, "conta.bin"));
        cofre.Guardar(conta);
        Assert.DoesNotContain("segredo-da-sessao", File.ReadAllText(Path.Combine(caixa.Raiz, "conta.bin")));
        Assert.Equal(conta, cofre.Ler());
    }
}

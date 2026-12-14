using System.Text.Json;

namespace Folga.Core;

public sealed record Unidade(string Nome, long Livre, long Total);

public sealed record AppPesado(string Nome, long Bytes);

public sealed record RetratoDoPc
{
    public DateTime Agora { get; init; } = DateTime.Now;
    public string Windows { get; init; } = "";
    public string Processador { get; init; } = "";
    public string Placa { get; init; } = "";
    public long Vram { get; init; }
    public long Ram { get; init; }
    public IReadOnlyList<Pente> Pentes { get; init; } = [];
    public IReadOnlyList<Tela> Telas { get; init; } = [];
    public IReadOnlyList<Disco> Discos { get; init; } = [];
    public PlacaNvidia? Nvidia { get; init; }
    public DateTime? Bios { get; init; }
    public bool Notebook { get; init; }
    public DriverInstalado? Driver { get; init; }
    public Memoria Memoria { get; init; } = new(0, 0, 0, 0);
    public IReadOnlyList<AppPesado> Apps { get; init; } = [];
    public Resumo Sensores { get; init; } = new(null, null, null, null, null, null, null, null, null, null, null, null, null, null);
    public IReadOnlyList<Unidade> Unidades { get; init; } = [];
    public IReadOnlyList<string> NoInicio { get; init; } = [];
    public int InicioDesligados { get; init; }
    public IReadOnlyList<Otimizacao> NaoAplicadas { get; init; } = [];
    public int Aplicadas { get; init; }
    public IReadOnlyList<string> Jogos { get; init; } = [];
    public IReadOnlyList<FpsDoJogo> Fps { get; init; } = [];
    public IReadOnlyList<Partida> Partidas { get; init; } = [];
    public IReadOnlyList<string> Dns { get; init; } = [];
    public IReadOnlyList<ResultadoDeRede> Testes { get; init; } = [];
    public IReadOnlyList<string> Falhas { get; init; } = [];

    public static RetratoDoPc Ler() => Ler(null);

    /// <param name="sensores">o app aberto passa os dele; sem isso, lê pelo app aberto ou direto</param>
    public static RetratoDoPc Ler(Func<Resumo>? sensores)
    {
        var falhas = new List<string>();
        T Tentar<T>(string oque, Func<T> ler, T reserva)
        {
            try { return ler(); }
            catch (Exception e)
            {
                falhas.Add($"{oque}: {e.Message}");
                return reserva;
            }
        }

        var vazio = new RetratoDoPc();
        var maquina = Tentar<Maquina?>("peças", Maquina.Ler, null);
        var inicio = Tentar("inicialização", Inicializacao.Listar, []);
        var otimizacoes = Tentar("otimizações", () =>
        {
            var otimizador = new Otimizador();
            return Otimizador.Todas.Select(o => (Item: o, Ligada: otimizador.Ligada(o))).ToList();
        }, []);
        var sessoes = Tentar("histórico de FPS", () => HistoricoDeFps.Ler(), []);

        return vazio with
        {
            Windows = Tentar("Windows", MeuPc.Windows, ""),
            Processador = Tentar("processador", MeuPc.Processador, ""),
            Placa = maquina?.Gpu ?? "",
            Vram = maquina?.VramBytes ?? 0,
            Ram = maquina?.RamBytes ?? 0,
            Pentes = Tentar("memória instalada", MeuPc.Pentes, []),
            Telas = Tentar("monitores", MeuPc.Monitores, []),
            Discos = Tentar("discos", MeuPc.Discos, []),
            Nvidia = Tentar("placa NVIDIA", PlacaNvidia.Ler, null),
            Bios = Tentar("BIOS", MeuPc.DataDaBios, null),
            Notebook = Tentar("bateria", MeuPc.Notebook, false),
            Driver = Tentar("driver de vídeo", () => maquina == null ? null : Core.Driver.Ler(maquina.Gpu), null),
            Memoria = Tentar("memória", Core.Memoria.Ler, vazio.Memoria),
            Apps = Tentar<IReadOnlyList<AppPesado>>("apps", () => Agrupador.Agrupar().Apps.GroupBy(a => a.Nome)
                .Select(g => new AppPesado(g.Key, g.Sum(a => a.Privada))).OrderByDescending(a => a.Bytes).Take(8).ToList(), []),
            Sensores = Tentar("sensores", () => sensores?.Invoke() ?? DoAppAberto() ?? DiretoDosSensores(), vazio.Sensores),
            Unidades = Tentar<IReadOnlyList<Unidade>>("unidades", () => DriveInfo.GetDrives()
                .Where(d => d.DriveType == DriveType.Fixed && d.IsReady)
                .Select(d => new Unidade(d.Name.TrimEnd('\\'), d.TotalFreeSpace, d.TotalSize)).ToList(), []),
            NoInicio = inicio.Where(i => i.Ativo).Select(i => i.Nome).Distinct().ToList(),
            InicioDesligados = inicio.Count(i => !i.Ativo),
            NaoAplicadas = otimizacoes.Where(o => !o.Ligada).Select(o => o.Item).ToList(),
            Aplicadas = otimizacoes.Count(o => o.Ligada),
            Jogos = Tentar<IReadOnlyList<string>>("jogos", () => Core.Jogos.Listar().Select(j => j.Nome).ToList(), []),
            Fps = sessoes.Select(s => s.Jogo).Distinct().Select(nome => HistoricoDeFps.Resumir(sessoes, nome)).OfType<FpsDoJogo>().ToList(),
            Partidas = Tentar("partidas gravadas", () => new Partidas().Ler().Take(10).ToList(), []),
            Dns = Tentar<IReadOnlyList<string>>("DNS", () => new TrocaDeDns().Adaptadores()
                .Select(a => $"{a.Nome}: {ProvedoresDeDns.Nomear(a.Atuais)}{(a.Fixos.Length == 0 ? " (automático)" : "")}").ToList(), []),
            Testes = Tentar("testes de velocidade", () => new HistoricoDeRede().Ler().TakeLast(5).Reverse().ToList(), []),
            Falhas = falhas,
        };
    }

    private static Resumo? DoAppAberto()
    {
        try
        {
            string arquivo = Path.Combine(Config.Pasta, "api.json");
            if (!File.Exists(arquivo)) return null;
            using var api = JsonDocument.Parse(File.ReadAllText(arquivo));
            using var cliente = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
            using var pedido = new HttpRequestMessage(HttpMethod.Get, $"http://127.0.0.1:{api.RootElement.GetProperty("porta").GetInt32()}/status");
            pedido.Headers.Add("X-Folga", api.RootElement.GetProperty("senha").GetString());
            using var resposta = cliente.Send(pedido);
            if (!resposta.IsSuccessStatusCode) return null;
            using var corpo = JsonDocument.Parse(resposta.Content.ReadAsStream());
            return corpo.RootElement.GetProperty("sensores").Deserialize<Resumo>();
        }
        catch (Exception e) when (e is IOException or HttpRequestException or TaskCanceledException or JsonException or KeyNotFoundException or UnauthorizedAccessException or InvalidOperationException)
        {
            return null;
        }
    }

    private static Resumo DiretoDosSensores()
    {
        using var sensores = new Sensores();
        sensores.Ler();
        Thread.Sleep(600);
        return sensores.Ler().Resumo;
    }
}

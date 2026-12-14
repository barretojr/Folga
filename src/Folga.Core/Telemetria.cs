using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Folga.Core;

/// <summary>Peças em números redondos: o suficiente para saber em que PCs o Folga roda, pouco para reconhecer um PC.</summary>
public sealed record MaquinaResumo(
    string Gpu, int VramGb, int Threads, int RamGb, int Largura, int Altura, int Hertz, string Cpu = "", string Driver = "");

public sealed record FalhaEnviada(DateTime Quando, string Texto);

/// <summary>Uma partida do histórico de FPS. As peças já vão no pacote.</summary>
public sealed record PartidaEnviada(DateTime Inicio, string Jogo, string Loja, int Segundos, double FpsMedio, double Baixo1);

/// <summary>O que o app junta na hora de enviar, além das peças e dos erros.</summary>
public sealed record DadosDeUso(
    string Processador = "", string Driver = "", bool Instalado = false, IReadOnlyList<string>? Otimizacoes = null,
    IReadOnlyList<SessaoDeFps>? Partidas = null, IReadOnlyList<ResultadoDeRede>? Redes = null);

/// <summary>O que sai deste PC quando a pessoa liga o envio. Nada além disto.</summary>
public sealed record PacoteDeTelemetria(
    int Esquema, string Instalacao, string Versao, string Windows, bool Administrador, MaquinaResumo? Maquina, List<FalhaEnviada> Falhas,
    bool Instalado, IReadOnlyList<string> Otimizacoes, Dictionary<string, int> Telas, List<PartidaEnviada> Partidas,
    List<ResultadoDeRede> Redes);

/// <summary>
/// Monta e envia a telemetria para o servidor do projeto. Com o envio desligado (de fábrica), nada é montado nem enviado.
/// </summary>
public static class Telemetria
{
    public const int Esquema = 2;

    public const string ServidorPadrao = EnderecoDaNuvem.Padrao;

    /// <summary>O que a pessoa lê antes de ligar. Mudou o pacote, mude aqui e em docs/privacidade.txt.</summary>
    public const string Explicacao =
        "Envia ao servidor do projeto: relatórios de erro (sem nome de usuário nem do computador), processador, placa de vídeo, driver, " +
        "memória e tela, versão do Folga e do Windows, otimizações ligadas, quais telas você abre, testes de velocidade e, se você " +
        "registra o FPS, o histórico com o nome dos jogos. Vai com um número sorteado, sem conta. Não vão arquivos, apps abertos nem " +
        "respostas da IA. Dá para desligar quando quiser.";

    public static string Servidor(Config config) => config.ServidorDeTelemetria.Length > 0 ? config.ServidorDeTelemetria : ServidorPadrao;
    // Os tetos mantêm o pacote abaixo do que o servidor aceita; o que sobrar vai no envio seguinte.
    private const int MaximoPorFalha = 8000, FalhasPorEnvio = 5, PartidasPorEnvio = 100, RedesPorEnvio = 50;

    private static readonly JsonSerializerOptions Envio = new(JsonSerializerDefaults.Web);
    private static readonly JsonSerializerOptions ParaLer = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    /// <summary>Só envia se a pessoa ligou, a internet está liberada e o endereço é https (http só para testar neste PC).</summary>
    public static bool Permitido(Config config, out Uri? url)
    {
        url = null;
        if (!config.EnviarTelemetria || !config.UsarInternet) return false;
        if (!Uri.TryCreate(Servidor(config).TrimEnd('/') + "/v1/telemetria", UriKind.Absolute, out var u)) return false;
        if (u.Scheme != Uri.UriSchemeHttps && !(u.Scheme == Uri.UriSchemeHttp && u.IsLoopback)) return false;
        url = u;
        return true;
    }

    public static MaquinaResumo Resumir(Maquina m) => new(
        m.Gpu, (int)Math.Round(m.VramBytes / 1073741824.0), m.Threads, (int)Math.Round(m.RamBytes / 1073741824.0), m.Largura, m.Altura, m.Hertz);

    /// <summary>Conta a abertura de uma tela, só para quem ligou o envio.</summary>
    public static void Contar(Config config, string tela)
    {
        if (config.EnviarTelemetria) config.TelasAbertas[tela] = config.TelasAbertas.GetValueOrDefault(tela) + 1;
    }

    /// <summary>Sorteia o número da instalação na primeira vez. Só entra o que ainda não foi enviado.</summary>
    public static PacoteDeTelemetria Montar(
        Config config, Maquina? maquina, string versao, string? pastaDeFalhas = null, DadosDeUso? uso = null)
    {
        if (config.IdDaInstalacao.Length == 0) config.IdDaInstalacao = Guid.NewGuid().ToString("N");
        uso ??= new DadosDeUso();
        return new PacoteDeTelemetria(Esquema, config.IdDaInstalacao, versao, Environment.OSVersion.Version.ToString(),
            Environment.IsPrivilegedProcess,
            maquina is null ? null : Resumir(maquina) with { Cpu = uso.Processador, Driver = uso.Driver },
            [.. FalhasNovas(config, pastaDeFalhas).Take(FalhasPorEnvio)],
            uso.Instalado, uso.Otimizacoes ?? [], new(config.TelasAbertas),
            [.. (uso.Partidas ?? []).Where(p => !(p.Inicio <= config.TelemetriaPartidasAte)).OrderBy(p => p.Inicio).Take(PartidasPorEnvio)
                .Select(p => new PartidaEnviada(p.Inicio, Falhas.Limpar(p.Jogo), p.Loja, p.Segundos, p.FpsMedio, p.Baixo1))],
            [.. (uso.Redes ?? []).Where(r => !(r.Quando <= config.TelemetriaRedesAte)).OrderBy(r => r.Quando).Take(RedesPorEnvio)]);
    }

    /// <summary>O texto do pacote, para a pessoa conferir antes de ligar.</summary>
    public static string Previa(PacoteDeTelemetria pacote) => JsonSerializer.Serialize(pacote, ParaLer);

    private static List<FalhaEnviada> FalhasNovas(Config config, string? pasta)
    {
        var novas = new List<FalhaEnviada>();
        foreach (var arquivo in Falhas.Listar(pasta))
        {
            // O nome do arquivo é a hora da falha (veja Falhas.Registrar).
            if (!DateTime.TryParseExact(Path.GetFileNameWithoutExtension(arquivo), "yyyyMMdd-HHmmss-fff",
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out var quando)) continue;
            if (config.TelemetriaEnviadaAte is { } ate && quando <= ate) continue;
            try
            {
                // Limpa de novo: o arquivo pode ter sido gravado por uma versão antiga ou mexido à mão.
                string texto = Falhas.Limpar(File.ReadAllText(arquivo));
                novas.Add(new FalhaEnviada(quando, texto.Length > MaximoPorFalha ? texto[..MaximoPorFalha] : texto));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
        novas.Sort((a, b) => a.Quando.CompareTo(b.Quando));
        return novas;
    }

    /// <returns>true se o servidor aceitou. Nunca lança: falha de rede só significa tentar depois. O chamador salva a configuração.</returns>
    public static async Task<bool> EnviarSePermitido(
        HttpClient cliente, Config config, Maquina? maquina, string versao, string? pastaDeFalhas = null, DadosDeUso? uso = null,
        CancellationToken ct = default)
    {
        if (!Permitido(config, out var url)) return false;
        var pacote = Montar(config, maquina, versao, pastaDeFalhas, uso);
        try
        {
            using var prazo = CancellationTokenSource.CreateLinkedTokenSource(ct);
            prazo.CancelAfter(TimeSpan.FromSeconds(15));
            using var conteudo = new StringContent(JsonSerializer.Serialize(pacote, Envio), Encoding.UTF8, "application/json");
            using var resposta = await cliente.PostAsync(url, conteudo, prazo.Token);
            if (!resposta.IsSuccessStatusCode) return false;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException) { return false; }
        if (pacote.Falhas.Count > 0) config.TelemetriaEnviadaAte = pacote.Falhas[^1].Quando;
        if (pacote.Partidas.Count > 0) config.TelemetriaPartidasAte = pacote.Partidas[^1].Inicio;
        if (pacote.Redes.Count > 0) config.TelemetriaRedesAte = pacote.Redes[^1].Quando;
        // Desconta o que foi, para não perder o que se abriu enquanto o envio andava.
        foreach (var (tela, vezes) in pacote.Telas)
            if ((config.TelasAbertas[tela] = config.TelasAbertas.GetValueOrDefault(tela) - vezes) <= 0) config.TelasAbertas.Remove(tela);
        return true;
    }
}

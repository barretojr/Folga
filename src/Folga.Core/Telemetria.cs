using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Folga.Core;

/// <summary>Peças em números redondos: o suficiente para saber em que PCs o Folga roda, pouco para reconhecer um PC.</summary>
public sealed record MaquinaResumo(string Gpu, int VramGb, int Threads, int RamGb, int Largura, int Altura, int Hertz);

public sealed record FalhaEnviada(DateTime Quando, string Texto);

/// <summary>O que sai deste PC quando a pessoa liga o envio. Nada além disto.</summary>
public sealed record PacoteDeTelemetria(
    int Esquema, string Instalacao, string Versao, string Windows, bool Administrador, MaquinaResumo? Maquina, List<FalhaEnviada> Falhas);

/// <summary>
/// Monta e envia a telemetria para o servidor do projeto. Ainda não há servidor: com <see cref="ServidorPadrao"/> vazio,
/// ou o envio desligado, nada é montado nem enviado.
/// </summary>
public static class Telemetria
{
    public const int Esquema = 1;

    /// <summary>Endereço do servidor do projeto. Vazio até o servidor existir: enquanto for, a pessoa nem é convidada a ligar o envio.</summary>
    public const string ServidorPadrao = "";

    public static string Servidor(Config config) => config.ServidorDeTelemetria.Length > 0 ? config.ServidorDeTelemetria : ServidorPadrao;
    private const int MaximoPorFalha = 8000;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };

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

    /// <summary>Sorteia o número da instalação na primeira vez. Só as falhas novas entram.</summary>
    public static PacoteDeTelemetria Montar(Config config, Maquina? maquina, string versao, string? pastaDeFalhas = null)
    {
        if (config.IdDaInstalacao.Length == 0) config.IdDaInstalacao = Guid.NewGuid().ToString("N");
        return new PacoteDeTelemetria(Esquema, config.IdDaInstalacao, versao, Environment.OSVersion.Version.ToString(),
            Environment.IsPrivilegedProcess, maquina is null ? null : Resumir(maquina), FalhasNovas(config, pastaDeFalhas));
    }

    /// <summary>O texto do pacote, para a pessoa conferir antes de ligar.</summary>
    public static string Previa(PacoteDeTelemetria pacote) => JsonSerializer.Serialize(pacote, Json);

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
        HttpClient cliente, Config config, Maquina? maquina, string versao, string? pastaDeFalhas = null, CancellationToken ct = default)
    {
        if (!Permitido(config, out var url)) return false;
        var pacote = Montar(config, maquina, versao, pastaDeFalhas);
        try
        {
            using var prazo = CancellationTokenSource.CreateLinkedTokenSource(ct);
            prazo.CancelAfter(TimeSpan.FromSeconds(15));
            using var conteudo = new StringContent(JsonSerializer.Serialize(pacote, Json), Encoding.UTF8, "application/json");
            using var resposta = await cliente.PostAsync(url, conteudo, prazo.Token);
            if (!resposta.IsSuccessStatusCode) return false;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException) { return false; }
        if (pacote.Falhas.Count > 0) config.TelemetriaEnviadaAte = pacote.Falhas[^1].Quando;
        return true;
    }
}

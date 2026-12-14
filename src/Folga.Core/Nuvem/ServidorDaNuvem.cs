using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Folga.Core;

/// <summary>O que o servidor do projeto diz sobre as versões.</summary>
/// <param name="Versao">a liberada: nada acima dela é oferecido</param>
/// <param name="Minima">abaixo dela a instalação foi desativada</param>
/// <param name="Notas">o que mudou na liberada</param>
/// <param name="Toque">quando o dono apertou o botão do som, em ms desde 1970</param>
/// <param name="IdadeDoToque">há quanto tempo, pelo relógio do servidor: o do PC pode estar errado</param>
/// <param name="Som">hash do som a tocar; nulo é o assobio do app</param>
public sealed record Liberacao(Version Versao, Version? Minima = null, string? Notas = null, long Toque = 0, TimeSpan IdadeDoToque = default, string? Som = null);

public interface IPublicacoesDaNuvem
{
    /// <returns>null quando o servidor não respondeu ou não liberou nada: aí vale o GitHub, para ninguém ficar sem correção</returns>
    Task<Liberacao?> VersaoLiberada(bool testes, CancellationToken ct = default);

    Task<List<Aviso>> Avisos(CancellationToken ct = default);

    /// <returns>o arquivo daquele hash; null quando não veio ou não é ele</returns>
    Task<byte[]?> Som(string hash, CancellationToken ct = default);

    /// <summary>Fica ligado e entrega cada sinal, um de cada vez, até a conexão cair ou <paramref name="continuar"/> negar.</summary>
    /// <returns>true quando chegou a ligar</returns>
    Task<bool> Ouvir(Func<Sinal, Task> aoChegar, Func<bool> continuar, CancellationToken ct = default);

    /// <returns>o catálogo de peças publicado; null quando não há ou o servidor não respondeu</returns>
    Task<string?> Pecas(CancellationToken ct = default);
}

public interface IContaNaNuvem
{
    /// <returns>null quando o código não vale mais</returns>
    Task<Conta?> TrocarCodigo(string codigo, string? verificador, CancellationToken ct = default);

    Task SalvarPerfil(Conta conta, PerfilDoPc perfil, CancellationToken ct = default);

    /// <returns>null quando a conta ainda não tem perfil salvo</returns>
    Task<PerfilDoPc?> BaixarPerfil(Conta conta, CancellationToken ct = default);

    /// <param name="apagarConta">false só encerra a sessão deste PC</param>
    Task Sair(Conta conta, bool apagarConta, CancellationToken ct = default);
}

/// <summary>Só fala HTTP. O servidor devolve dados: nunca programa, comando ou endereço de download.</summary>
public sealed class ServidorDaNuvem(HttpClient cliente, Uri endereco) : IPublicacoesDaNuvem, IContaNaNuvem
{
    /// <summary>O servidor gratuito dorme e leva cerca de 1 minuto para acordar: desistir antes ignoraria a versão liberada.</summary>
    private static readonly TimeSpan Acordar = TimeSpan.FromSeconds(90);

    public async Task<Liberacao?> VersaoLiberada(bool testes, CancellationToken ct = default)
    {
        try
        {
            using var limite = ComPrazo(ct);
            using var resposta = await cliente.GetAsync(Rota("/v1/versao/" + (testes ? "teste" : "final")), limite.Token);
            if (resposta.StatusCode != HttpStatusCode.OK) return null;
            var corpo = await resposta.Content.ReadFromJsonAsync<JsonElement>(limite.Token);
            if (corpo.ValueKind != JsonValueKind.Object) return null;
            string? Texto(string nome) => corpo.TryGetProperty(nome, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
            long toque = corpo.TryGetProperty("toque", out var h) && h.ValueKind == JsonValueKind.Number && h.TryGetInt64(out long ms) &&
                         ms is > 0 and < 253402300799999 ? ms : 0;
            var idade = toque == 0 ? default : (resposta.Headers.Date ?? DateTimeOffset.UtcNow) - DateTimeOffset.FromUnixTimeMilliseconds(toque);
            return Version.TryParse(Texto("versao"), out var versao)
                ? new Liberacao(versao, Version.TryParse(Texto("minima"), out var minima) ? minima : null, Texto("notas"), toque, idade, Texto("som"))
                : null;
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException or JsonException or NotSupportedException) { return null; }
    }

    public async Task<byte[]?> Som(string hash, CancellationToken ct = default)
    {
        // Só o hash vem do servidor: o endereço é sempre este, e o conteúdo tem de bater com ele.
        if (hash.Length != 64 || !hash.All(char.IsAsciiHexDigitLower)) return null;
        try
        {
            using var limite = ComPrazo(ct);
            using var resposta = await cliente.GetAsync(Rota("/v1/sons/" + hash), HttpCompletionOption.ResponseHeadersRead, limite.Token);
            if (resposta.StatusCode != HttpStatusCode.OK) return null;
            await using var corpo = await resposta.Content.ReadAsStreamAsync(limite.Token);
            var buffer = new byte[Brincadeira.MaiorArquivo + 1];
            int lidos = await corpo.ReadAtLeastAsync(buffer, buffer.Length, throwOnEndOfStream: false, limite.Token);
            if (lidos > Brincadeira.MaiorArquivo) return null;
            var dados = buffer[..lidos];
            return Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(dados)) == hash ? dados : null;
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException or IOException) { return null; }
    }

    public async Task<bool> Ouvir(Func<Sinal, Task> aoChegar, Func<bool> continuar, CancellationToken ct = default)
    {
        bool ligou = false;
        // O servidor manda uma batida a cada 25 s: silêncio de 90 s é conexão morta (PC que dormiu, Wi-Fi que trocou).
        var silencio = TimeSpan.FromSeconds(90);
        using var vigia = CancellationTokenSource.CreateLinkedTokenSource(ct);
        try
        {
            vigia.CancelAfter(silencio);
            using var resposta = await cliente.GetAsync(Rota("/v1/eventos"), HttpCompletionOption.ResponseHeadersRead, vigia.Token);
            if (resposta.StatusCode != HttpStatusCode.OK) return false;
            using var leitor = new StreamReader(await resposta.Content.ReadAsStreamAsync(vigia.Token));
            ligou = true;
            while (continuar() && await leitor.ReadLineAsync(vigia.Token) is { } linha)
            {
                if (Sinal.Ler(linha) is { } sinal)
                {
                    vigia.CancelAfter(Timeout.InfiniteTimeSpan); // o que o app faz com o sinal não conta como silêncio
                    await aoChegar(sinal);
                }
                vigia.CancelAfter(silencio);
            }
        }
        catch (Exception e) when (e is HttpRequestException or IOException || (e is OperationCanceledException && !ct.IsCancellationRequested)) { }
        return ligou;
    }

    public async Task<List<Aviso>> Avisos(CancellationToken ct = default)
    {
        try
        {
            using var limite = ComPrazo(ct);
            var lista = await cliente.GetFromJsonAsync<List<Aviso>>(Rota("/v1/avisos"), limite.Token);
            return lista?.Where(a => a is { Id.Length: > 0, Titulo.Length: > 0, Texto.Length: > 0 }).ToList() ?? [];
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException or JsonException or NotSupportedException) { return []; }
    }

    public async Task<string?> Pecas(CancellationToken ct = default)
    {
        try
        {
            using var limite = ComPrazo(ct);
            using var resposta = await cliente.GetAsync(Rota("/v1/pecas"), limite.Token);
            return resposta.StatusCode == HttpStatusCode.OK ? await resposta.Content.ReadAsStringAsync(limite.Token) : null;
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException) { return null; }
    }

    public async Task<Conta?> TrocarCodigo(string codigo, string? verificador, CancellationToken ct = default)
    {
        using var resposta = await cliente.PostAsJsonAsync(Rota("/v1/sessao"), new { codigo, verificador }, ct);
        if (resposta.StatusCode == HttpStatusCode.Unauthorized) return null;
        resposta.EnsureSuccessStatusCode();
        var corpo = await resposta.Content.ReadFromJsonAsync<JsonElement>(ct);
        return new Conta(corpo.GetProperty("token").GetString()!, corpo.GetProperty("nome").GetString() ?? "");
    }

    public async Task SalvarPerfil(Conta conta, PerfilDoPc perfil, CancellationToken ct = default)
    {
        using var resposta = await Mandar(HttpMethod.Put, "/v1/perfil", conta, JsonContent.Create(perfil), ct);
        resposta.EnsureSuccessStatusCode();
    }

    public async Task<PerfilDoPc?> BaixarPerfil(Conta conta, CancellationToken ct = default)
    {
        using var resposta = await Mandar(HttpMethod.Get, "/v1/perfil", conta, null, ct);
        if (resposta.StatusCode == HttpStatusCode.NotFound) return null;
        resposta.EnsureSuccessStatusCode();
        var corpo = await resposta.Content.ReadFromJsonAsync<JsonElement>(ct);
        return corpo.GetProperty("dados").Deserialize<PerfilDoPc>(JsonSerializerOptions.Web);
    }

    public async Task Sair(Conta conta, bool apagarConta, CancellationToken ct = default)
    {
        using var resposta = await Mandar(HttpMethod.Delete, apagarConta ? "/v1/conta" : "/v1/sessao", conta, null, ct);
        resposta.EnsureSuccessStatusCode();
    }

    private Uri Rota(string caminho) => new(endereco, caminho);

    private static CancellationTokenSource ComPrazo(CancellationToken ct)
    {
        var limite = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limite.CancelAfter(Acordar);
        return limite;
    }

    private Task<HttpResponseMessage> Mandar(HttpMethod metodo, string caminho, Conta conta, HttpContent? corpo, CancellationToken ct)
    {
        var pedido = new HttpRequestMessage(metodo, Rota(caminho)) { Content = corpo };
        pedido.Headers.Authorization = new("Bearer", conta.Token);
        return cliente.SendAsync(pedido, ct);
    }
}

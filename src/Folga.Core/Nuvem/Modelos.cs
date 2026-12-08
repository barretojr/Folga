namespace Folga.Core;

public sealed record Conta(string Token, string Nome);

public sealed record Aviso(string Id, string Titulo, string Texto, string? Otimizacao = null, string? GpuContem = null, int? RamGbMaximo = null);

/// <summary>Sem endereço, nada de nuvem aparece nem é chamado.</summary>
public static class EnderecoDaNuvem
{
    public const string Padrao = "https://folga.onrender.com";

    public static Uri? De(Config config)
    {
        string endereco = config.ServidorDaNuvem.Length > 0 ? config.ServidorDaNuvem : Padrao;
        return Uri.TryCreate(endereco, UriKind.Absolute, out var uri) &&
               (uri.Scheme == Uri.UriSchemeHttps || (uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback)) ? uri : null;
    }
}

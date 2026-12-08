using System.Security.Cryptography;
using System.Text.Json;

namespace Folga.Core;

public interface ICofreDaConta
{
    Conta? Ler();
    void Guardar(Conta conta);
    void Esquecer();
}

/// <summary>Cifrada pelo Windows para este usuário: copiar o arquivo para outro PC não serve.</summary>
public sealed class CofreDaConta(string? arquivo = null) : ICofreDaConta
{
    private readonly string _arquivo = arquivo ?? Path.Combine(Config.Pasta, "conta.bin");

    public void Guardar(Conta conta)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_arquivo)!);
        if (!Config.PodeGravar(_arquivo)) throw new IOException("A pasta de dados do Folga é um link.");
        File.WriteAllBytes(_arquivo, ProtectedData.Protect(JsonSerializer.SerializeToUtf8Bytes(conta), null, DataProtectionScope.CurrentUser));
    }

    public Conta? Ler()
    {
        try
        {
            return File.Exists(_arquivo) &&
                   JsonSerializer.Deserialize<Conta>(ProtectedData.Unprotect(File.ReadAllBytes(_arquivo), null, DataProtectionScope.CurrentUser))
                       is { Token.Length: > 0 } conta ? conta : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or CryptographicException or JsonException) { return null; }
    }

    public void Esquecer() => File.Delete(_arquivo);
}

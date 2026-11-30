using System.Diagnostics;
using Folga.Core;

namespace Folga.Tests;

/// <summary>Um "computador de mentira" numa pasta temporária. Nada fora dela é tocado.</summary>
public sealed class Caixa : IDisposable
{
    public string Raiz { get; } = Pastas.Normalizar(Path.Combine(Path.GetTempPath(), "folga-testes", Guid.NewGuid().ToString("N")));
    private readonly List<string> _juncoes = [];

    public Pastas Pastas { get; }

    public Caixa()
    {
        string home = Path.Combine(Raiz, "usuario");
        string local = Path.Combine(home, "AppData", "Local");
        Pastas = new Pastas(home, Path.Combine(local, "Temp"), local,
                            Path.Combine(home, "AppData", "Roaming"), Path.Combine(Raiz, "ProgramData"))
        {
            Pessoais = [Path.Combine(home, "Documents"), Path.Combine(home, "Desktop")],
            DoSistema = [Path.Combine(Raiz, "Windows")],
            Windows = Path.Combine(Raiz, "Windows"),
        };
        foreach (var p in new[] { home, local, Pastas.Temp, Pastas.RoamingAppData, Pastas.ProgramData, Pastas.Downloads })
            Directory.CreateDirectory(p);
    }

    public string Criar(string caminho, int bytes = 10, int diasAtras = 0)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(caminho)!);
        File.WriteAllBytes(caminho, new byte[bytes]);
        if (diasAtras > 0) File.SetLastWriteTimeUtc(caminho, DateTime.UtcNow.AddDays(-diasAtras));
        return caminho;
    }

    public void Juncao(string link, string destino)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(link)!);
        using var p = Process.Start(new ProcessStartInfo("cmd.exe", $"/c mklink /J \"{link}\" \"{destino}\"")
        { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true })!;
        p.StandardOutput.ReadToEnd();
        p.WaitForExit();
        Assert.True((File.GetAttributes(link) & FileAttributes.ReparsePoint) != 0, "não criou a junção");
        _juncoes.Add(link);
    }

    public void Dispose()
    {
        // Junções saem primeiro, sem recursão, para a faxina nunca atravessar um link.
        foreach (var j in _juncoes) if (Directory.Exists(j)) Directory.Delete(j, recursive: false);
        if (!Directory.Exists(Raiz)) return;
        foreach (var f in Directory.EnumerateFiles(Raiz, "*", SearchOption.AllDirectories)) File.SetAttributes(f, FileAttributes.Normal);
        Directory.Delete(Raiz, recursive: true);
    }
}

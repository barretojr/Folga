using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Folga.Core;

public sealed class OpcoesDeProcesso
{
    public bool LivrarNucleoZero { get; set; }
    public bool SoFisicos { get; set; }
    public bool SoDesempenho { get; set; }
    public bool PrioridadeAlta { get; set; }
    public string Executavel { get; set; } = "";

    public bool MexeNoProcesso => LivrarNucleoZero || SoFisicos || SoDesempenho || PrioridadeAlta;
}

public sealed record Nucleo(ulong Mascara, int Classe);

public static class ProcessoDoJogo
{
    public static ulong Mascara(IReadOnlyList<Nucleo> nucleos, OpcoesDeProcesso opcoes)
    {
        ulong todos = nucleos.Aggregate(0UL, (soma, n) => soma | n.Mascara);
        var escolhidos = nucleos.ToList();
        if (opcoes.SoDesempenho && escolhidos.Count > 0)
        {
            int melhor = escolhidos.Max(n => n.Classe);
            escolhidos.RemoveAll(n => n.Classe < melhor);
        }
        if (opcoes.LivrarNucleoZero) escolhidos.RemoveAll(n => (n.Mascara & 1) != 0);
        ulong mascara = escolhidos.Aggregate(0UL, (soma, n) => soma | (opcoes.SoFisicos ? n.Mascara & (~n.Mascara + 1) : n.Mascara));
        return System.Numerics.BitOperations.PopCount(mascara) < 2 ? todos : mascara;
    }

    public static bool Aplicar(Process processo, IReadOnlyList<Nucleo> nucleos, OpcoesDeProcesso opcoes)
    {
        try
        {
            ulong mascara = Mascara(nucleos, opcoes);
            if (mascara != 0 && mascara != Mascara(nucleos, new OpcoesDeProcesso())) processo.ProcessorAffinity = (nint)mascara;
            if (opcoes.PrioridadeAlta) processo.PriorityClass = ProcessPriorityClass.High;
            return true;
        }
        catch (Exception e) when (e is Win32Exception or InvalidOperationException or NotSupportedException) { return false; }
    }

    public static List<Nucleo> Nucleos()
    {
        uint tamanho = 0;
        GetLogicalProcessorInformationEx(0, null, ref tamanho);
        var dados = new byte[tamanho];
        if (tamanho == 0 || !GetLogicalProcessorInformationEx(0, dados, ref tamanho)) return [];
        var nucleos = new List<Nucleo>();
        for (int i = 0; i + 48 <= tamanho; i += BitConverter.ToInt32(dados, i + 4))
        {
            if (BitConverter.ToUInt16(dados, i + 40) == 0) nucleos.Add(new Nucleo(BitConverter.ToUInt64(dados, i + 32), dados[i + 9]));
            if (BitConverter.ToInt32(dados, i + 4) <= 0) break;
        }
        return nucleos;
    }

    public static string? Preferencia(string? atual, bool dedicada)
    {
        var partes = (atual ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries)
            .Where(p => !p.StartsWith("GpuPreference=", StringComparison.OrdinalIgnoreCase)).ToList();
        if (dedicada) partes.Add("GpuPreference=2");
        return partes.Count == 0 ? null : string.Join(";", partes) + ";";
    }

    private const string ChaveDaPlaca = @"Software\Microsoft\DirectX\UserGpuPreferences";

    public static bool UsaPlacaDedicada(string executavel)
    {
        using var chave = Registry.CurrentUser.OpenSubKey(ChaveDaPlaca);
        return (chave?.GetValue(executavel) as string)?.Contains("GpuPreference=2;", StringComparison.OrdinalIgnoreCase) == true;
    }

    public static void UsarPlacaDedicada(string executavel, bool dedicada)
    {
        using var chave = Registry.CurrentUser.CreateSubKey(ChaveDaPlaca);
        if (Preferencia(chave.GetValue(executavel) as string, dedicada) is { } valor) chave.SetValue(executavel, valor);
        else chave.DeleteValue(executavel, throwOnMissingValue: false);
    }

    public static string? ExecutavelProvavel(Jogo jogo)
    {
        var opcoes = new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 4, IgnoreInaccessible = true };
        var biblioteca = new Biblioteca([], [jogo]);
        try
        {
            return new DirectoryInfo(jogo.Pasta).EnumerateFiles("*.exe", opcoes)
                .Where(a => HistoricoDeFps.AcharJogo(Path.GetFileNameWithoutExtension(a.Name), a.FullName, biblioteca, _ => []) != null)
                .MaxBy(a => a.Length)?.FullName;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetLogicalProcessorInformationEx(int relacao, byte[]? dados, ref uint tamanho);
}

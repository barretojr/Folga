using System.Diagnostics;
using Microsoft.Win32;

namespace Folga.Core;

/// <summary>
/// O driver PawnIO (namazso), que os sensores usam para temperatura, consumo e clock da CPU e ventoinhas da
/// placa-mãe. É um programa gratuito de terceiros: o Folga não o carrega junto, instala pelo winget.
/// </summary>
public static class PawnIo
{
    public static bool Instalado()
    {
        foreach (var raiz in new[] { RegistryView.Registry64, RegistryView.Registry32 })
        {
            using var maquina = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, raiz);
            using var chave = maquina.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\PawnIO");
            if (chave != null) return true;
        }
        return false;
    }

    public const string ArgumentosDoWinget =
        "install --id namazso.PawnIO --exact --source winget --silent --accept-source-agreements --accept-package-agreements";

    /// <summary>Instala sem janela. O Windows pede permissão de administrador se o Folga não tiver.</summary>
    /// <returns>true se o driver está instalado ao terminar</returns>
    public static async Task<bool> Instalar(CancellationToken ct = default)
    {
        if (Instalado()) return true;
        if (Instalador.Winget() is not { } winget) return false;
        try
        {
            using var processo = Process.Start(new ProcessStartInfo(winget, ArgumentosDoWinget) { UseShellExecute = false, CreateNoWindow = true });
            if (processo == null) return false;
            await processo.WaitForExitAsync(ct);
        }
        catch (System.ComponentModel.Win32Exception) { return false; }
        return Instalado();
    }
}

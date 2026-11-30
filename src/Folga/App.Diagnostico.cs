// Só na compilação de depuração: abre, analisa (só leitura) e fecha a janela várias vezes para achar vazamento.
#if DEBUG
using System.Diagnostics;
using System.Runtime.CompilerServices;

namespace Folga;

public partial class App
{
    private async Task TestarReaberturaAsync(string arquivo)
    {
        var linhas = new List<string>();
        try
        {
            Config.AvisouBandeja = true; // para não gravar nada na configuração
            var janelas = new List<WeakReference>();
            for (int volta = 1; volta <= 5; volta++)
            {
                janelas.Add(await UmaVoltaAsync());
                await Task.Delay(1500);
                DevolverMemoria();
                using var eu = Process.GetCurrentProcess();
                linhas.Add($"volta {volta}: janelas fechadas ainda na memória={janelas.Count(j => j.IsAlive)} " +
                           $"heap={GC.GetTotalMemory(true) / 1048576.0:0.0} MB reservada={eu.PrivateMemorySize64 / 1048576.0:0} MB");
            }
        }
        catch (Exception e) { linhas.Add(e.ToString()); }
        File.WriteAllLines(arquivo, linhas);
        Shutdown();
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private async Task<WeakReference> UmaVoltaAsync()
    {
        MostrarPainel();
        var janela = _janela!;
        await Task.Delay(1000);
        await janela.PercorrerAbasAsync();
        janela.Close();
        return new WeakReference(janela);
    }
}
#endif

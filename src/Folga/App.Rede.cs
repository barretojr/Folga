using System.Runtime.InteropServices;
using System.Windows.Threading;
using Folga.Core;

namespace Folga;

public partial class App
{
    private DispatcherTimer? _relogioDaRede;
    private DateTime? _ultimaTentativaDeRede;

    public HistoricoDeRede HistoricoDeRede { get; } = new();
    public bool TestandoRede { get; private set; }

    public void LigarTesteDeRede()
    {
        _relogioDaRede = new DispatcherTimer { Interval = TimeSpan.FromMinutes(1) };
        _relogioDaRede.Tick += async (_, _) => await TestarRedeSeForHora();
        _relogioDaRede.Start();
    }

    private async Task TestarRedeSeForHora()
    {
        if (!Config.UsarInternet || TestandoRede || Config.IntervaloDoTesteDeRede <= 0) return;
        var ultimo = _ultimaTentativaDeRede ?? HistoricoDeRede.Ler().LastOrDefault()?.Quando;
        if (!HistoricoDeRede.HoraDeTestar(ultimo, DateTime.Now, Config.IntervaloDoTesteDeRede)) return;
        try
        {
            if (MedindoGargalo || await Task.Run(JogandoAgora)) return;
        }
        catch (Exception e)
        {
            Falhas.Registrar(e, "teste de rede", Contexto());
            return;
        }
        await TestarRedeAsync();
    }

    public async Task<bool> TestarRedeAsync(Action<string>? andamento = null)
    {
        if (TestandoRede) return false;
        TestandoRede = true;
        _ultimaTentativaDeRede = DateTime.Now;
        try
        {
            if (await HistoricoDeRede.Medir(andamento) is not { } resultado) return false;
            HistoricoDeRede.Anotar(resultado);
            return true;
        }
        catch (Exception e)
        {
            Falhas.Registrar(e, "teste de rede", Contexto());
            return false;
        }
        finally { TestandoRede = false; }
    }

    /// <summary>5 = o Windows está aceitando notificações (fora de tela cheia, apresentação e horário de silêncio).</summary>
    private static bool PodeFazerBarulho() => SHQueryUserNotificationState(out int estado) == 0 && estado == 5 && !JogandoAgora();

    private static bool JogandoAgora() =>
        (SHQueryUserNotificationState(out int estado) == 0 && estado is 2 or 3 or 4) ||
        JogoDoProcesso(Core.HistoricoDeFps.ProcessoNaFrente()) != null;

    [DllImport("shell32.dll")]
    private static extern int SHQueryUserNotificationState(out int estado);
}

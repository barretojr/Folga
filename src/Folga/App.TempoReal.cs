using Folga.Core;

namespace Folga;

public partial class App
{
    private readonly CancellationTokenSource _fimDoCanal = new();

    /// <summary>
    /// Mantém a conexão com o servidor, para o som, a versão e os avisos chegarem na hora. Caiu, liga de novo; enquanto
    /// isso vale a consulta de 5 em 5 minutos.
    /// </summary>
    private async void OuvirServidor(IPublicacoesDaNuvem servidor)
    {
        for (int tentativas = 0; !_fimDoCanal.IsCancellationRequested;)
        {
            try
            {
                if (Config.UsarInternet && await servidor.Ouvir(Aconteceu, () => Config.UsarInternet, _fimDoCanal.Token)) tentativas = 0;
                await Task.Delay(Sinal.Espera(++tentativas, Random.Shared.NextDouble()), _fimDoCanal.Token);
            }
            catch (OperationCanceledException) { return; }
            catch (Exception e)
            {
                Falhas.Registrar(e, "tempo real", Contexto());
                await Task.Delay(TimeSpan.FromMinutes(5));
            }
        }
    }

    private async Task Aconteceu(Sinal sinal)
    {
        switch (sinal.Tipo)
        {
            case "som":
                await TocarSeMandaram(sinal.Toque, TimeSpan.Zero, sinal.Som);
                break;
            case "versao":
                _ = ProcurarAtualizacao(aoAbrir: false); // sem esperar: não pode atrasar um som que venha atrás
                break;
            case "aviso": // publicado agora: não espera o intervalo entre avisos
                _proximosAvisos = DateTime.MinValue;
                _ = MostrarAvisos();
                break;
        }
    }
}

using System.Diagnostics;
using System.Text.Json;
using System.Windows.Threading;
using Folga.Core;

namespace Folga;

/// <summary>Sensores, FPS, abertura de jogos e o servidor do Ulanzi Deck.</summary>
public partial class App
{
    private ApiLocal? _api;
    private DispatcherTimer? _descanso;

    public Sensores Sensores { get; } = new();
    public Quadros Quadros { get; } = new();

    public string LigarApi()
    {
        if (_descanso == null)
        {
            _descanso = new DispatcherTimer { Interval = TimeSpan.FromSeconds(20) };
            _descanso.Tick += (_, _) => Task.Run(() =>
            {
                Sensores.DescansarSeParado(TimeSpan.FromSeconds(60));
                Quadros.DescansarSeParado(TimeSpan.FromSeconds(60));
            });
            _descanso.Start();
        }
        _api?.Dispose();
        _api = null;
        if (!Config.UlanziAtivo) return "Integração desligada.";
        // Só abre a porta local em quem tem o programa do Ulanzi.
        string dados = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        if (!Directory.Exists(Path.Combine(dados, "Ulanzi")) && !Directory.Exists(Path.Combine(dados, "UlanziDeck")))
            return "Ulanzi Deck não encontrado neste PC.";
        try { _api = new ApiLocal(Atender); return "Integração com o Ulanzi ligada."; }
        catch (Exception e) when (e is System.Net.Sockets.SocketException or System.IO.IOException or UnauthorizedAccessException)
        {
            return "Não consegui ligar a integração: " + e.Message;
        }
    }

    private async Task<string?> Atender(string metodo, string caminho, string valor)
    {
        switch (metodo, caminho)
        {
            case ("GET", "/tecla") when valor.StartsWith("app:", StringComparison.Ordinal) && int.TryParse(valor[4..], out int posicao):
                return JsonSerializer.Serialize(await Task.Run(() => Teclas.DesenharApp(posicao)));
            case ("GET", "/tecla"):
                var imagem = await Task.Run(() => Teclas.Desenhar(valor, this));
                return imagem == null ? null : JsonSerializer.Serialize(new { png = imagem });
            case ("POST", "/apertar"):
                var aperto = await Teclas.Apertar(valor, this);
                return aperto == null ? null : JsonSerializer.Serialize(aperto);
            case ("GET", "/status"):
                return await Task.Run(() => JsonSerializer.Serialize(new { memoria = Memoria.Ler(), sensores = Sensores.Ler().Resumo }));
            case ("POST", "/painel"):
                await Dispatcher.InvokeAsync(MostrarPainel);
                return "{}";
            case ("POST", "/grupo"):
                var resumo = await await Dispatcher.InvokeAsync(() => FecharGrupoAsync(avisar: true));
                return JsonSerializer.Serialize(new { resumo });
            default:
                return null;
        }
    }

    /// <summary>Abre o jogo pelo Explorer, que roda sem administrador mesmo quando o Folga tem.</summary>
    public async Task<string> Jogar(Jogo jogo)
    {
        if (jogo.Abrir == null) return "Não sei como abrir este jogo.";
        string antes = "";
        if (Config.ModoJogoAoJogar)
        {
            // Não fecha o launcher que o próprio jogo precisa.
            if (Config.Grupo.Count > 0) antes = await FecharGrupoAsync(avisar: false, poupar: jogo.Loja) + "\n";
        }
        string explorer = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
        Process.Start(new ProcessStartInfo(explorer, $"\"{jogo.Abrir}\"") { UseShellExecute = false })?.Dispose();
        return antes + $"Abrindo {jogo.Nome}…";
    }

    private void DesligarServicos()
    {
        _descanso?.Stop();
        if (Gravando) TerminarGargalo();
        _relogioDoGargalo?.Stop();
        _relogioDoFps?.Stop();
        _relogioDaRede?.Stop();
        _relogioDaIa?.Stop();
        _relogioDosProcessos?.Stop();
        GuardarPartida();
        _api?.Dispose();
        Quadros.Dispose();
        Sensores.Dispose();
    }
}

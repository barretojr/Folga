namespace Folga.Core;

/// <summary>
/// As escolhas da primeira abertura. Nada vai para o <see cref="Config"/> até <see cref="Aplicar"/>: quem pula,
/// ou fecha a janela, fica com os padrões de sempre.
/// </summary>
public sealed class ConfiguracaoInicial(Config config)
{
    public bool Internet { get; set; } = config.UsarInternet;
    public bool AtualizarAoAbrir { get; set; } = config.AtualizarAoAbrir;
    public bool InstalarSemAtrapalhar { get; set; } = config.AtualizarSemAtrapalhar;
    public bool IaLigada { get; set; } = config.IaLigada;
    public bool IaDiaria { get; set; } = config.IaAutomatica;
    public bool ModoJogo { get; set; } = config.ModoJogoAoJogar;
    public bool RegistrarFps { get; set; } = config.RegistrarFps;
    public bool EnviarTelemetria { get; set; } = config.EnviarTelemetria;

    /// <summary>Só na primeira abertura. Quem já usava o Folga antes do assistente (null) não é interrompido.</summary>
    public static bool DeveAparecer(Config config) => config.ConfiguracaoInicialFeita == false;

    /// <summary>Sem servidor do projeto, a pergunta sobre ajudar a melhorar o Folga nem aparece.</summary>
    public static bool OferecerTelemetria(Config config) => Telemetria.Servidor(config).Length > 0;

    public void Aplicar(Config config)
    {
        config.UsarInternet = Internet;
        config.AtualizarAoAbrir = AtualizarAoAbrir;
        config.AtualizarSemAtrapalhar = InstalarSemAtrapalhar;
        config.IaLigada = IaLigada;
        config.IaAutomatica = IaLigada && IaDiaria;
        config.ModoJogoAoJogar = ModoJogo;
        config.RegistrarFps = RegistrarFps;
        // Sem internet liberada o envio não funciona: não fica ligado "no escuro".
        if (OferecerTelemetria(config)) config.EnviarTelemetria = Internet && EnviarTelemetria;
        config.ConfiguracaoInicialFeita = true;
    }
}

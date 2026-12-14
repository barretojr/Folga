using System.Text.Json;

namespace Folga.Core;

/// <summary>Preferências em %AppData%\Folga\config.json.</summary>
public sealed class Config
{
    public string AtalhoPainel { get; set; } = "Ctrl+Alt+F9";
    public string AtalhoGrupo { get; set; } = "Ctrl+Alt+F10";
    /// <summary>Chaves dos apps fechados de uma vez pelo atalho.</summary>
    public List<string> Grupo { get; set; } = [];
    public bool AvisarMemoria { get; set; } = true;
    public bool AvisouBandeja { get; set; }
    /// <summary>Servidor local (só neste PC, com senha) usado pelo plugin do Ulanzi Deck.</summary>
    public bool UlanziAtivo { get; set; } = true;
    public bool ModoJogoAoJogar { get; set; } = true;
    public bool RegistrarFps { get; set; }
    public int IntervaloDoTesteDeRede { get; set; }
    public string AtalhoGravar { get; set; } = "Ctrl+Alt+F8";
    public List<string> ItensDoOverlay { get; set; } = Overlay.Padrao();
    public int TamanhoDoOverlay { get; set; } = 1;
    public int FormatoDoOverlay { get; set; }
    public int OpacidadeDoOverlay { get; set; } = 85;
    public bool IaLigada { get; set; }
    public bool IaAutomatica { get; set; }
    public bool IaAposPartida { get; set; }
    public string IaModelo { get; set; } = "haiku";
    public int IaLimiteDiario { get; set; } = 3;
    public int CantoDoOverlay { get; set; }
    public List<BlocoDoPainel> BlocosDoPainel { get; set; } = Painel.Padrao();
    public Dictionary<string, OpcoesDeProcesso> ProcessoPorJogo { get; set; } = [];
    public int IntervaloSensoresMs { get; set; } = 2000;
    public string AtalhoMonitor { get; set; } = "Ctrl+Alt+F11";
    public string DriverAvisado { get; set; } = "";
    /// <summary>Consultar sozinho se há versão nova do Folga e do driver. Veja docs/privacidade.txt.</summary>
    public bool UsarInternet { get; set; } = true;
    /// <summary>Também atualizar para as pré-releases (branch pre-release).</summary>
    public bool ReceberTestes { get; set; }
    public bool AtualizarAoAbrir { get; set; } = true;
    /// <summary>Ligado de fábrica: é o que garante que toda instalação consiga receber correção, sem a pessoa precisar agir.</summary>
    public bool AtualizarSemAtrapalhar { get; set; } = true;
    /// <summary>Última versão que se tentou instalar sozinho, para não repetir se falhar.</summary>
    public string TentouAtualizarPara { get; set; } = "";
    public DateTime? TentouAtualizarEm { get; set; }
    /// <summary>Ligada de fábrica; a pessoa desliga em Ajustes.</summary>
    public bool SomDeBrincadeira { get; set; } = true;
    public long UltimoToque { get; set; }
    public DateTime? TocouEm { get; set; }

    /// <summary>
    /// null = a configuração é de antes do assistente (quem já usava não é interrompido); false = primeira abertura, o assistente
    /// ainda vai aparecer; true = feito ou pulado.
    /// </summary>
    public bool? ConfiguracaoInicialFeita { get; set; }
    /// <summary>Mandar erros, peças e uso para o servidor do projeto (veja <see cref="Telemetria.Explicacao"/>). Só liga se a pessoa pedir.</summary>
    public bool EnviarTelemetria { get; set; }
    /// <summary>Troca o servidor padrão (<see cref="Telemetria.ServidorPadrao"/>), para testes.</summary>
    public string ServidorDeTelemetria { get; set; } = "";
    /// <summary>Número sorteado ao ligar o envio. Não vem de peça nem de conta: apagar daqui cria outro.</summary>
    public string IdDaInstalacao { get; set; } = "";
    /// <summary>Falhas até este instante já foram enviadas.</summary>
    public DateTime? TelemetriaEnviadaAte { get; set; }
    public DateTime? TelemetriaPartidasAte { get; set; }
    public DateTime? TelemetriaRedesAte { get; set; }
    public DateTime? TelemetriaUltimoEnvio { get; set; }
    /// <summary>Quantas vezes cada tela foi aberta desde o último envio.</summary>
    public Dictionary<string, int> TelasAbertas { get; set; } = [];

    /// <summary>Troca o <see cref="EnderecoDaNuvem.Padrao"/>, para testes.</summary>
    public string ServidorDaNuvem { get; set; } = "";
    /// <summary>Avisos do servidor já mostrados, para não repetir.</summary>
    public List<string> AvisosVistos { get; set; } = [];

    public static string Pasta { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Folga");
    public static string ArquivoPadrao => Path.Combine(Pasta, "config.json");

    /// <summary>Como administrador, não grava através de um link: ele poderia apontar para uma pasta do sistema.</summary>
    public static bool PodeGravar(string arquivo, bool? elevado = null)
    {
        if (!(elevado ?? Environment.IsPrivilegedProcess)) return true;
        static bool Link(string c) =>
            (File.Exists(c) || Directory.Exists(c)) && (File.GetAttributes(c) & FileAttributes.ReparsePoint) != 0;
        return !Link(arquivo) && !Link(Path.GetDirectoryName(arquivo)!);
    }

    public static Config Carregar(string? arquivo = null)
    {
        try
        {
            string f = arquivo ?? ArquivoPadrao;
            if (File.Exists(f))
            {
                var lida = JsonSerializer.Deserialize<Config>(File.ReadAllText(f)) ?? new Config();
                lida.ItensDoOverlay = Overlay.Migrar(lida.ItensDoOverlay);
                return lida;
            }
        }
        catch (JsonException)
        {
            // Guarda o arquivo estragado de lado: o próximo Salvar passaria por cima dele.
            try { File.Copy(arquivo ?? ArquivoPadrao, (arquivo ?? ArquivoPadrao) + ".quebrado", overwrite: true); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return new Config();
    }

    public void Salvar(string? arquivo = null)
    {
        string f = arquivo ?? ArquivoPadrao;
        Directory.CreateDirectory(Path.GetDirectoryName(f)!);
        Gravar(f, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
    }

    /// <summary>Grava ao lado e troca de uma vez: queda de energia no meio não deixa o arquivo pela metade.</summary>
    /// <returns>false quando não é seguro gravar ali</returns>
    public static bool Gravar(string arquivo, string texto)
    {
        string novo = arquivo + ".novo";
        if (!PodeGravar(arquivo) || !PodeGravar(novo)) return false;
        File.WriteAllText(novo, texto);
        File.Move(novo, arquivo, overwrite: true);
        return true;
    }
}

public static class Formato
{
    public static string Bytes(long b)
    {
        double v = b;
        string[] u = ["B", "KB", "MB", "GB", "TB"];
        int i = 0;
        while (v >= 1024 && i < u.Length - 1) { v /= 1024; i++; }
        return i >= 3 ? $"{v:0.0} {u[i]}" : $"{v:0} {u[i]}";
    }
}

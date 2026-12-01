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
    public bool AtualizarSemAtrapalhar { get; set; }
    public int MinutosEntreProcuras { get; set; } = 60;
    /// <summary>Última versão que se tentou instalar sozinho, para não repetir se falhar.</summary>
    public string TentouAtualizarPara { get; set; } = "";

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
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { }
        return new Config();
    }

    public void Salvar(string? arquivo = null)
    {
        string f = arquivo ?? ArquivoPadrao;
        Directory.CreateDirectory(Path.GetDirectoryName(f)!);
        if (!PodeGravar(f)) return;
        File.WriteAllText(f, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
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

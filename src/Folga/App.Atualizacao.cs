using System.Diagnostics;
using System.Net.Http;
using System.Windows.Threading;
using Folga.Core;

namespace Folga;

/// <summary>Ao abrir, atualiza sozinho. Já aberto, só avisa e deixa a pessoa escolher a hora.</summary>
public partial class App
{
    private DispatcherTimer? _procura;
    private Version? _avisada;
    private bool _atualizando, _naBandeja;

    /// <summary>Versão mais nova encontrada, se houver.</summary>
    public Novidade? Novidade { get; private set; }

    /// <summary>Muda quando há novidade ou o andamento da atualização anda.</summary>
    public event Action? AtualizacaoMudou;

    public string AndamentoDaAtualizacao { get; private set; } = "";

    /// <summary>O portátil é um arquivo só: não tem o Folga.dll do lado.</summary>
    private static bool Portatil =>
        Environment.ProcessPath is { } exe && exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) &&
        !File.Exists(Path.Combine(Path.GetDirectoryName(exe)!, "Folga.dll"));

    // Portátil aberto como administrador não troca o próprio arquivo: a pasta dele não é protegida.
    private static bool SabeSeAtualizar => Instalado || (Portatil && !Environment.IsPrivilegedProcess);

    private static string PastaDeBaixados => Path.Combine(AppContext.BaseDirectory, "atualizacao");

    private void IniciarAtualizacao(bool naBandeja)
    {
        _naBandeja = naBandeja;
        ApagarSobras();
        _procura = new DispatcherTimer { Interval = TimeSpan.FromHours(6) };
        _procura.Tick += async (_, _) => { if (Config.UsarInternet) await ProcurarAtualizacao(aoAbrir: false); };
        _procura.Start();
        if (Config.UsarInternet) _ = ProcurarAtualizacao(aoAbrir: true);
    }

    private static void ApagarSobras()
    {
        try
        {
            if (Instalado && Directory.Exists(PastaDeBaixados)) Directory.Delete(PastaDeBaixados, recursive: true);
            if (Portatil)
            {
                File.Delete(Environment.ProcessPath + ".antigo");
                File.Delete(Environment.ProcessPath + ".novo");
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } // fica para a próxima
    }

    /// <returns>frase para mostrar em Ajustes</returns>
    public async Task<string> ProcurarAtualizacao(bool aoAbrir)
    {
        if (_atualizando) return AndamentoDaAtualizacao;
        try
        {
            using var cliente = Atualizacao.Cliente();
            Novidade = await Atualizacao.Procurar(cliente, Version.Parse(Versao), Config.ReceberTestes);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException
                                      or KeyNotFoundException or InvalidOperationException)
        {
            return "Não consegui falar com o GitHub. Tento de novo mais tarde.";
        }
        AtualizacaoMudou?.Invoke();
        if (Novidade is not { } nova) return $"Você já está na versão mais nova ({Versao}).";

        // Se já tentou esta versão ao abrir e continua na antiga, só avisa: nada de ficar em laço.
        if (aoAbrir && Config.AtualizarAoAbrir && SabeSeAtualizar && Config.TentouAtualizarPara != nova.Versao.ToString())
        {
            Config.TentouAtualizarPara = nova.Versao.ToString();
            Config.Salvar();
            _bandeja?.Avisar($"Atualizando o Folga para {nova.Versao}", "Ele fecha e reabre sozinho.");
            await Atualizar();
        }
        else if (_avisada != nova.Versao)
        {
            _avisada = nova.Versao;
            _bandeja?.Avisar($"Folga {nova.Versao} disponível", "Clique para abrir o painel e atualizar.");
        }
        return $"Há uma versão nova: {nova.Versao}.";
    }

    public async Task Atualizar()
    {
        if (_atualizando || _fechandoGrupo || Novidade is not { } nova) return;
        string? url = Instalado ? nova.Instalador : nova.Portatil;
        if (!SabeSeAtualizar || url == null || nova.Somas == null)
        {
            // Sem como trocar com segurança: abre a página da versão, pelo Explorer (sem administrador).
            string explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
            Process.Start(new ProcessStartInfo(explorer, nova.Pagina) { UseShellExecute = false })?.Dispose();
            return;
        }

        _atualizando = true;
        try
        {
            Andar($"Baixando a versão {nova.Versao}…");
            using var cliente = Atualizacao.Cliente();
            if (Instalado)
            {
                // Dentro de Arquivos de Programas: um programa comum não consegue trocar o instalador baixado.
                Directory.CreateDirectory(PastaDeBaixados);
                string instalador = Path.Combine(PastaDeBaixados, $"Folga-{nova.Versao}-instalador.exe");
                await Atualizacao.Baixar(cliente, url, nova.Somas, instalador);
                Andar("Instalando…");
                string reabrir = _naBandeja && _janela == null ? "/REABRIRNABANDEJA" : "/REABRIR";
                Reiniciar(instalador, $"/VERYSILENT /SUPPRESSMSGBOXES /NORESTART {reabrir}");
            }
            else
            {
                string exe = Environment.ProcessPath!;
                await Atualizacao.Baixar(cliente, url, nova.Somas, exe + ".novo");
                Atualizacao.Trocar(exe, exe + ".novo");
                Reiniciar(exe, _naBandeja && _janela == null ? "--tray" : "");
            }
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or IOException
                                      or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            _atualizando = false;
            Andar("Não consegui atualizar: " + e.Message);
        }
    }

    private void Andar(string texto)
    {
        AndamentoDaAtualizacao = texto;
        AtualizacaoMudou?.Invoke();
    }

    /// <summary>Solta a trava de instância única antes de chamar quem vai ocupar o lugar.</summary>
    private void Reiniciar(string programa, string argumentos)
    {
        SoltarInstancia();
        try { Process.Start(new ProcessStartInfo(programa, argumentos) { UseShellExecute = false })?.Dispose(); }
        catch { SouAPrimeira(); throw; }
        Shutdown();
    }
}

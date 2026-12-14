using System.Diagnostics;
using Folga.Core;
using Microsoft.Win32;

namespace Folga;

public partial class App
{
    private const string ChaveDoLink = @"Software\Classes\folga";

    /// <summary>A primeira conferência espera um pouco: quem acabou de abrir não é recebido com um aviso.</summary>
    private DateTime _proximosAvisos = DateTime.Now.AddMinutes(5);
    private IPublicacoesDaNuvem? _publicacoes;
    private DateTime _proximasPecas = DateTime.Now.AddMinutes(2), _proximaTelemetria = DateTime.Now.AddMinutes(3);

    /// <summary>null enquanto não há servidor configurado.</summary>
    public ServicoDeConta? Conta { get; private set; }

    private void LigarNuvem()
    {
        Calculadora.CarregarDoCache();
        if (EnderecoDaNuvem.De(Config) is not { } endereco) return;
        var servidor = new ServidorDaNuvem(Atualizacao.Cliente(), endereco);
        _publicacoes = servidor;
        OuvirServidor(servidor);
        Conta = new ServicoDeConta(servidor, new LoginPeloNavegador(endereco, servidor, AbrirNoNavegador), new CofreDaConta(), new Otimizador());
        try { RegistrarLink(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException) { Falhas.Registrar(e, "link folga://", Contexto()); }
    }

    /// <summary>Pelo Explorer, para o navegador não herdar a permissão de administrador.</summary>
    private static void AbrirNoNavegador(Uri endereco) => Process.Start(new ProcessStartInfo(
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"),
        $"\"{endereco.AbsoluteUri}\"") { UseShellExecute = false })?.Dispose();

    /// <summary>
    /// O instalador registra folga:// para a máquina; o portátil se registra para o usuário. O instalado apaga o registro
    /// do usuário, que passaria na frente e abriria um portátil antigo.
    /// </summary>
    private static void RegistrarLink()
    {
        if (Instalado) { Registry.CurrentUser.DeleteSubKeyTree(ChaveDoLink, throwOnMissingSubKey: false); return; }
        using var chave = Registry.CurrentUser.CreateSubKey(ChaveDoLink);
        chave.SetValue("", "URL:Folga");
        chave.SetValue("URL Protocol", "");
        using var comando = chave.CreateSubKey(@"shell\open\command");
        comando.SetValue("", $"\"{Environment.ProcessPath}\" \"%1\"");
    }

    private async Task EntrarPeloLink()
    {
        if (Conta == null || LinkDoApp.Retirar() is not { } codigo) return;
        MostrarPainel();
        try
        {
            var resultado = await Conta.EntrarPeloLink(codigo, nome => Dialogo.Perguntar(_janela!, "Entrar neste PC?",
                $"Um link pediu para conectar o Folga à conta de {nome}.\n\nSó confirme se foi você que clicou em \"Abrir no Folga\" no site.", "Entrar"));
            if (resultado == EntradaPeloLink.Entrou) _bandeja?.Avisar("Folga", "Conta conectada.");
            if (resultado == EntradaPeloLink.Vencida) _bandeja?.Avisar("Folga", "O link venceu. Gere outro no site.");
        }
        catch (Exception e)
        {
            Falhas.Registrar(e, "entrar pelo link", Contexto());
            _bandeja?.Avisar("Folga", "Não consegui entrar: " + e.Message);
        }
        _janela?.MostrarConta();
    }

    /// <summary>O catálogo de peças publicado no servidor, uma vez por dia.</summary>
    private async Task BuscarPecas()
    {
        if (_publicacoes == null || DateTime.Now < _proximasPecas || !Config.UsarInternet) return;
        _proximasPecas = DateTime.Now.AddDays(1);
        if (await _publicacoes.Pecas() is { } json && Calculadora.Usar(json)) Calculadora.Guardar(json);
    }

    internal static (Maquina, DadosDeUso) DadosDaTelemetria()
    {
        var m = Maquina.Ler();
        var otimizador = new Otimizador();
        return (m, new DadosDeUso(MeuPc.Processador(), Driver.Ler(m.Gpu)?.Versao ?? "", Instalado,
            [.. Otimizador.Todas.Where(o => otimizador.Ligada(o)).Select(o => o.Id)],
            HistoricoDeFps.Ler(), new HistoricoDeRede().Ler()));
    }

    /// <summary>Uma vez por dia, só de quem ligou, e nunca durante um jogo. Falhou, tenta daqui a uma hora.</summary>
    private async Task EnviarTelemetria()
    {
        if (DateTime.Now < _proximaTelemetria || !Telemetria.Permitido(Config, out _)) return;
        if (Config.TelemetriaUltimoEnvio is { } ultimo && (DateTime.Now - ultimo).Duration() < TimeSpan.FromDays(1)) return;
        _proximaTelemetria = DateTime.Now.AddHours(1);
        try
        {
            if (await Task.Run(JogandoAgora)) return;
            var (maquina, uso) = await Task.Run(DadosDaTelemetria);
            using var cliente = Atualizacao.Cliente();
            if (!await Telemetria.EnviarSePermitido(cliente, Config, maquina, Versao, uso: uso)) return;
            Config.TelemetriaUltimoEnvio = DateTime.Now;
            Config.Salvar();
        }
        catch (Exception e) { Falhas.Registrar(e, "telemetria", Contexto()); }
    }

    /// <summary>Uma vez por dia, no máximo um aviso, em balão na bandeja. Nunca aplica nada sozinho.</summary>
    private Maquina? _pecas;

    private async Task MostrarAvisos()
    {
        if (_publicacoes == null || DateTime.Now < _proximosAvisos || !Config.UsarInternet) return;
        _proximosAvisos = DateTime.Now.AddMinutes(15);
        try
        {
            if (await Task.Run(JogandoAgora)) { _proximosAvisos = DateTime.Now.AddMinutes(30); return; }
            var avisos = await _publicacoes.Avisos();
            if (avisos.All(a => Config.AvisosVistos.Contains(a.Id))) return;
            var aviso = await Task.Run(() =>
            {
                var m = _pecas ??= Maquina.Ler(); // as peças não mudam com o app aberto
                var otimizador = new Otimizador();
                return EscolhaDeAviso.Escolher(avisos, Config.AvisosVistos, m.Gpu, (int)Math.Round(m.RamBytes / 1073741824.0),
                                               id => otimizador.Ligada(Otimizador.Todas.Single(o => o.Id == id)));
            });
            if (aviso == null) return;
            _proximosAvisos = DateTime.Now.AddDays(1); // no máximo um balão por dia
            _bandeja?.Avisar(aviso.Titulo, aviso.Texto);
            Config.AvisosVistos = [.. Config.AvisosVistos.Append(aviso.Id).TakeLast(100)];
            Config.Salvar();
        }
        catch (Exception e) { Falhas.Registrar(e, "avisos", Contexto()); }
    }
}

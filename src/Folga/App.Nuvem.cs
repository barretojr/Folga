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

    /// <summary>null enquanto não há servidor configurado.</summary>
    public ServicoDeConta? Conta { get; private set; }

    private void LigarNuvem()
    {
        if (EnderecoDaNuvem.De(Config) is not { } endereco) return;
        var servidor = new ServidorDaNuvem(Atualizacao.Cliente(), endereco);
        _publicacoes = servidor;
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
            if (resultado == EntradaPeloLink.Entrou) _bandeja?.Avisar("Folga", "Conta conectada. Está em Ajustes.");
            if (resultado == EntradaPeloLink.Vencida) _bandeja?.Avisar("Folga", "O link venceu. Gere outro no site.");
        }
        catch (Exception e)
        {
            Falhas.Registrar(e, "entrar pelo link", Contexto());
            _bandeja?.Avisar("Folga", "Não consegui entrar: " + e.Message);
        }
        _janela?.MostrarConta();
    }

    /// <summary>Uma vez por dia, no máximo um aviso, em balão na bandeja. Nunca aplica nada sozinho.</summary>
    private async Task MostrarAvisos()
    {
        if (_publicacoes == null || DateTime.Now < _proximosAvisos || !Config.UsarInternet) return;
        _proximosAvisos = DateTime.Now.AddDays(1);
        try
        {
            if (await Task.Run(JogandoAgora)) { _proximosAvisos = DateTime.Now.AddMinutes(30); return; }
            var avisos = await _publicacoes.Avisos();
            if (avisos.Count == 0) return;
            var aviso = await Task.Run(() =>
            {
                var m = Maquina.Ler();
                var otimizador = new Otimizador();
                return EscolhaDeAviso.Escolher(avisos, Config.AvisosVistos, m.Gpu, (int)Math.Round(m.RamBytes / 1073741824.0),
                                               id => otimizador.Ligada(Otimizador.Todas.Single(o => o.Id == id)));
            });
            if (aviso == null) return;
            _bandeja?.Avisar(aviso.Titulo, aviso.Texto);
            Config.AvisosVistos = [.. Config.AvisosVistos.Append(aviso.Id).TakeLast(100)];
            Config.Salvar();
        }
        catch (Exception e) { Falhas.Registrar(e, "avisos", Contexto()); }
    }
}

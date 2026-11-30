using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Folga.Core;

namespace Folga;

public sealed record LinhaInicio(ItemInicializacao Item)
{
    public bool Ativo => Item.Ativo;
    public string Titulo => Item.Nome;
    public string Comando => Item.Comando;
    public string Detalhe => string.Join(" · ", new[]
    {
        Item.Detalhe,
        Item.TodosUsuarios ? "todos os usuários (precisa de administrador)" : "",
        Item.Nome.Contains("Vanguard", StringComparison.OrdinalIgnoreCase)
            ? "anti-cheat da Riot: desligado, o VALORANT só abre depois de religar e reiniciar o PC" : "",
    }.Where(s => s.Length > 0));
}

public sealed class LinhaGrupo(string chave, string nome, bool marcado, Action<string, bool> mudou) : Notifica
{
    private bool _marcado = marcado;
    public string Nome { get; } = nome;
    public bool Marcado { get => _marcado; set { if (Mudar(ref _marcado, value)) mudou(chave, value); } }
}

public partial class MainWindow
{
    private void IniciarAjustes()
    {
        CampoPainel.Text = _app.Config.AtalhoPainel;
        CampoGrupo.Text = _app.Config.AtalhoGrupo;
        ChkAvisar.IsChecked = _app.Config.AvisarMemoria;
        ChkDeck.IsChecked = _app.Config.UlanziAtivo;
        ChkAtualizar.IsChecked = _app.Config.AtualizarAoAbrir;
        ChkTestes.IsChecked = _app.Config.ReceberTestes;
        ChkInternet.IsChecked = _app.Config.UsarInternet;

        bool admin = Environment.IsPrivilegedProcess;
        BtnAdmin.Visibility = admin ? Visibility.Collapsed : Visibility.Visible;
        ModoTexto.Text = App.Instalado ? $"Versão instalada {App.Versao}, com permissão de administrador."
                       : admin ? $"Versão {App.Versao}, rodando como administrador."
                       : $"Versão {App.Versao}, sem permissão de administrador.";
        AvisoModo.Text = admin
            ? "Como administrador: os itens do sistema entram na análise."
            : "Itens do sistema (temporários do Windows, despejos, relatórios de erro) só aparecem como administrador.";
    }

    private async void MostrarAjustes()
    {
        ChkIniciar.IsChecked = App.AbreComWindows;
        MostrarEstadoAtalhos();

        List<AppAberto> abertos;
        try { abertos = await Task.Run(() => Agrupador.Agrupar().Apps); }
        catch (InvalidOperationException) { abertos = []; }

        var grupo = _app.Config.Grupo;
        var escolhidos = grupo.Select(c => (Chave: c, Nome: abertos
            .FirstOrDefault(a => a.Chave.Equals(c, StringComparison.OrdinalIgnoreCase))?.Nome ?? $"{c} (fechado)"));
        var outros = abertos.Where(a => !grupo.Contains(a.Chave, StringComparer.OrdinalIgnoreCase)).Select(a => (a.Chave, a.Nome));
        ListaGrupo.ItemsSource = escolhidos.Concat(outros)
            .Select(a => new LinhaGrupo(a.Chave, a.Nome, grupo.Contains(a.Chave, StringComparer.OrdinalIgnoreCase), DefinirNoGrupo))
            .ToList();
    }

    private void MostrarEstadoAtalhos()
    {
        EstadoPainel.Text = _app.AtalhoPainelOk ? "funcionando" : "não registrou: outro programa usa";
        EstadoGrupo.Text = _app.AtalhoGrupoOk ? "funcionando" : "não registrou: outro programa usa";
    }

    // Enquanto se grava um atalho, os atuais ficam desligados para a combinação chegar ao campo.
    private void CampoAtalho_Foco(object sender, KeyboardFocusChangedEventArgs e) => _app.PausarAtalhos();

    private void CampoAtalho_SemFoco(object sender, KeyboardFocusChangedEventArgs e)
    {
        _app.RegistrarAtalhos();
        MostrarEstadoAtalhos();
    }

    private void CampoAtalho_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        var tecla = e.Key == Key.System ? e.SystemKey : e.Key;
        if (tecla == Key.Tab) return;
        e.Handled = true;
        if (tecla is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift
            or Key.LWin or Key.RWin) return;

        uint mods = 0;
        var m = Keyboard.Modifiers;
        if (m.HasFlag(ModifierKeys.Control)) mods |= Atalho.Ctrl;
        if (m.HasFlag(ModifierKeys.Alt)) mods |= Atalho.Alt;
        if (m.HasFlag(ModifierKeys.Shift)) mods |= Atalho.Shift;
        if (m.HasFlag(ModifierKeys.Windows)) mods |= Atalho.Win;

        string texto = new Atalho(mods, (uint)KeyInterop.VirtualKeyFromKey(tecla)).ToString();
        if (!Atalho.Tentar(texto, out _))
        {
            AjustesStatus.Text = "Use Ctrl, Alt ou Win junto com uma letra, número ou tecla F.";
            return;
        }
        var campo = (System.Windows.Controls.TextBox)sender;
        string outro = campo == CampoPainel ? _app.Config.AtalhoGrupo : _app.Config.AtalhoPainel;
        if (texto == outro)
        {
            AjustesStatus.Text = "Os dois atalhos precisam ser diferentes.";
            return;
        }
        campo.Text = texto;
        if (campo == CampoPainel) _app.Config.AtalhoPainel = texto;
        else _app.Config.AtalhoGrupo = texto;
        _app.Config.Salvar();
        AjustesStatus.Text = "Atalho salvo.";
        Keyboard.ClearFocus();
        _app.RegistrarAtalhos();
        MostrarEstadoAtalhos();
    }

    private void Deck_Click(object sender, RoutedEventArgs e)
    {
        _app.Config.UlanziAtivo = ChkDeck.IsChecked == true;
        _app.Config.Salvar();
        AjustesStatus.Text = _app.LigarApi();
    }

    private void Avisar_Click(object sender, RoutedEventArgs e)
    {
        _app.Config.AvisarMemoria = ChkAvisar.IsChecked == true;
        _app.Config.Salvar();
    }

    private void Iniciar_Click(object sender, RoutedEventArgs e)
    {
        try { App.AbreComWindows = ChkIniciar.IsChecked == true; AjustesStatus.Text = ""; }
        catch (Exception ex) { AjustesStatus.Text = ex.Message; }
        ChkIniciar.IsChecked = App.AbreComWindows;
    }

    private void Internet_Click(object sender, RoutedEventArgs e)
    {
        _app.Config.UsarInternet = ChkInternet.IsChecked == true;
        _app.Config.Salvar();
    }

    private void Testes_Click(object sender, RoutedEventArgs e)
    {
        _app.Config.ReceberTestes = ChkTestes.IsChecked == true;
        _app.Config.Salvar();
    }

    private void AtualizarAoAbrir_Click(object sender, RoutedEventArgs e)
    {
        _app.Config.AtualizarAoAbrir = ChkAtualizar.IsChecked == true;
        _app.Config.Salvar();
    }

    private async void Procurar_Click(object sender, RoutedEventArgs e)
    {
        AjustesStatus.Text = "Procurando…";
        AjustesStatus.Text = await _app.ProcurarAtualizacao(aoAbrir: false);
    }

    private void MostrarNovidade()
    {
        if (_app.Novidade is not { } nova) { FaixaNovidade.Visibility = Visibility.Collapsed; return; }
        FaixaNovidade.Visibility = Visibility.Visible;
        string andamento = _app.AndamentoDaAtualizacao;
        NovidadeTexto.Text = andamento.Length > 0 ? andamento : $"Folga {nova.Versao} disponível (você tem a {App.Versao}).";
        BtnAtualizar.IsEnabled = andamento.Length == 0 || andamento.StartsWith("Não consegui", StringComparison.Ordinal);
    }

    private async void Atualizar_Click(object sender, RoutedEventArgs e) => await _app.Atualizar();

    private void Novidades_Click(object sender, RoutedEventArgs e)
    {
        if (_app.Novidade is { } nova) AbrirNoNavegador(nova.Pagina);
    }

    private void Admin_Click(object sender, RoutedEventArgs e) => _app.ReabrirComoAdministrador();

    // ----- inicialização do Windows -----

    private void MostrarInicializacao()
    {
        var itens = Inicializacao.Listar();
        ListaInicio.ItemsSource = itens.Select(i => new LinhaInicio(i)).ToList();
        InicioStatus.Text = $"{itens.Count(i => i.Ativo)} ligados de {itens.Count}.";
    }

    private void Inicio_Click(object sender, RoutedEventArgs e)
    {
        if (ItemDe<LinhaInicio>(sender) is not { } linha) return;
        var caixa = (System.Windows.Controls.CheckBox)sender;
        bool ligar = caixa.IsChecked == true;
        try
        {
            Inicializacao.Definir(linha.Item, ligar);
            InicioStatus.Text = $"{linha.Titulo}: {(ligar ? "ligado" : "desligado")}.";
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException)
        {
            caixa.IsChecked = linha.Item.Ativo;
            InicioStatus.Text = "Para mudar este, use \"Reabrir como administrador\" em Ajustes.";
        }
    }
}

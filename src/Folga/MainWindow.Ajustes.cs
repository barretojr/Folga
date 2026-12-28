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
        ChkAvisar.IsChecked = _app.Config.AvisarMemoria;
        ChkDeck.IsChecked = _app.Config.UlanziAtivo;
        ChkAtualizar.IsChecked = _app.Config.AtualizarAoAbrir;
        ChkSemAtrapalhar.IsChecked = _app.Config.AtualizarSemAtrapalhar;
        ChkTestes.IsChecked = _app.Config.ReceberTestes;
        ChkInternet.IsChecked = _app.Config.UsarInternet;
        ChkTelemetria.IsChecked = _app.Config.EnviarTelemetria;
        ChkSom.IsChecked = _app.Config.SomDeBrincadeira;
        TelemetriaTexto.Text = Core.Telemetria.Explicacao;

        bool admin = Environment.IsPrivilegedProcess;
        BtnAdmin.Visibility = admin ? Visibility.Collapsed : Visibility.Visible;
        ModoTexto.Text = App.Instalado ? $"Versão instalada {App.Versao}, com permissão de administrador."
                       : admin ? $"Versão {App.Versao}, rodando como administrador."
                       : $"Versão {App.Versao}, sem permissão de administrador.";
        AvisoModo.Text = admin
            ? "Como administrador: os itens do sistema entram na análise."
            : "Itens do sistema (temporários do Windows, Windows Update, instaladores de driver, despejos, relatórios de erro) só aparecem como administrador.";
    }

    private async void MostrarAjustes()
    {
        ChkIniciar.IsChecked = App.AbreComWindows;
        CartaoDeAtalhos.Mostrar(_app);
        CartaoDasIas.Mostrar();
        CartaoDoGasto.Mostrar(_app);
        if (_app.UltimaProcura is { } quando)
            AjustesStatus.Text = $"Última procura por versão nova: {HistoricoDeRede.Ha(quando, DateTime.Now)}.";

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

    /// <summary>Atualiza o item do menu (com o nome de quem entrou) e a página da conta.</summary>
    public void MostrarConta()
    {
        string? nome = _app.Conta?.Atual?.Nome;
        AbaConta.Visibility = _app.Conta != null ? Visibility.Visible : Visibility.Collapsed;
        // Num TextBlock, para o "_" de um nome não virar tecla de atalho.
        AbaConta.Content = new System.Windows.Controls.TextBlock { Text = nome ?? "Entrar", TextTrimming = TextTrimming.CharacterEllipsis };
        AbaConta.ToolTip = nome is null ? "Entrar na sua conta (opcional)" : "Conectado como " + nome;
        CartaoDaConta.Mostrar(_app);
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

    private void Telemetria_Click(object sender, RoutedEventArgs e)
    {
        _app.Config.EnviarTelemetria = ChkTelemetria.IsChecked == true;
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

    private void SemAtrapalhar_Click(object sender, RoutedEventArgs e)
    {
        _app.Config.AtualizarSemAtrapalhar = ChkSemAtrapalhar.IsChecked == true;
        _app.Config.Salvar();
    }

    private void Som_Click(object sender, RoutedEventArgs e)
    {
        _app.Config.SomDeBrincadeira = ChkSom.IsChecked == true;
        _app.Config.Salvar();
        // Ao ligar, toca uma vez: a pessoa ouve o que é.
        if (_app.Config.SomDeBrincadeira) _ = App.TocarBrincadeira();
    }

    private async void Procurar_Click(object sender, RoutedEventArgs e)
    {
        AjustesStatus.Text = "Procurando…";
        AjustesStatus.Text = await _app.ProcurarAtualizacao(aoAbrir: false);
    }

    private void MostrarNovidade()
    {
        // Versão desativada: o resto da janela para de responder, inclusive pelo teclado.
        if (_app.Obrigatoria != (Bloqueio.Visibility == Visibility.Visible))
        {
            foreach (UIElement parte in Corpo.Children) parte.IsEnabled = parte == Bloqueio || !_app.Obrigatoria;
            Bloqueio.Visibility = _app.Obrigatoria ? Visibility.Visible : Visibility.Collapsed;
        }
        if (_app.Novidade is not { } nova) { FaixaNovidade.Visibility = Visibility.Collapsed; return; }
        FaixaNovidade.Visibility = Visibility.Visible;
        string andamento = _app.AndamentoDaAtualizacao;
        NovidadeTexto.Text = andamento.Length > 0 ? andamento : $"Folga {nova.Versao} disponível (você tem a {App.Versao}).";
        BtnAtualizar.IsEnabled = andamento.Length == 0 || andamento.StartsWith("Não consegui", StringComparison.Ordinal);
        NovidadeTexto.ToolTip = _app.NotasDaNovidade;
        BtnAtualizarTravado.IsEnabled = BtnAtualizar.IsEnabled;
        BloqueioTexto.Text = andamento.Length > 0 ? andamento : $"Atualize para a {nova.Versao} para continuar usando o Folga.";
        BloqueioNotas.Text = _app.NotasDaNovidade ?? "";
    }

    private async void Atualizar_Click(object sender, RoutedEventArgs e) => await _app.Atualizar();

    private void Novidades_Click(object sender, RoutedEventArgs e)
    {
        if (_app.Novidade is { } nova) AbrirNoNavegador(nova.Pagina);
    }

    private void Admin_Click(object sender, RoutedEventArgs e) => _app.ReabrirComoAdministrador();

    private void ConfigInicial_Click(object sender, RoutedEventArgs e)
    {
        _app.AbrirConfiguracaoInicial();
        IniciarAjustes();
        MostrarAjustes();
    }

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

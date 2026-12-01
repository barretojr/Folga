// Páginas Apps (instalar pelo winget) e Ferramentas (reparo e testes), e o cartão do Boost.
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using Folga.Core;
using CheckBox = System.Windows.Controls.CheckBox;
using Orientation = System.Windows.Controls.Orientation;

namespace Folga;

internal static class CartaoBoost
{
    private static string QuandoVale(Efeito e) => e switch
    {
        Efeito.Reiniciar => "vale depois de reiniciar",
        Efeito.SairDaConta => "vale ao entrar de novo",
        _ => "já vale",
    };

    private static async Task Aplicar(Window dono, Otimizador otimizador, List<Otimizacao> ajustes, Action<string> avisar)
    {
        var janela = new Andamento(dono, "Aplicando o Boost");
        var passos = ajustes.Select(o => janela.Passo(o.Titulo)).ToList();
        int feitos = 0;
        string atual = "";
        janela.Ler = () => ((double)feitos / ajustes.Count, atual);
        janela.Show();

        var aplicados = new List<Otimizacao>();
        var falhas = new List<string>();
        for (int i = 0; i < ajustes.Count && !janela.Cancelamento.IsCancellationRequested; i++, feitos++)
        {
            var o = ajustes[i];
            atual = o.Titulo + ": " + o.Descricao;
            passos[i].Text = "aplicando…";
            try
            {
                await Task.Run(() => otimizador.Aplicar(o));
                passos[i].Text = "feito · " + QuandoVale(o.Efeito);
                aplicados.Add(o);
            }
            catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException or System.Security.SecurityException
                                          or System.ComponentModel.Win32Exception)
            {
                passos[i].Text = "o Windows não deixou";
                falhas.Add(o.Titulo);
            }
        }

        var efeito = aplicados.Select(o => o.Efeito).DefaultIfEmpty(Efeito.NaHora).Max();
        string depois = efeito switch
        {
            Efeito.Reiniciar => "Reinicie o PC para tudo valer.",
            Efeito.SairDaConta => "Não precisa reiniciar agora: o resto vale na próxima vez que entrar na sua conta.",
            _ => "Não precisa reiniciar.",
        };
        string resumo = $"{aplicados.Count} de {ajustes.Count} aplicados." + (falhas.Count > 0 ? " Falharam: " + string.Join(", ", falhas) + "." : "") + " " + depois;
        janela.Terminar(resumo);
        avisar(resumo);
    }

    public static Border Criar(Otimizador otimizador, Action<string> avisar, Action recarregar)
    {
        int pontos = Boost.Pontos(otimizador);
        var textos = new StackPanel();
        textos.Children.Add(new TextBlock { Text = $"Boost: {pontos} de 100", Style = Pecas.Estilo("Big") });
        textos.Children.Add(new System.Windows.Controls.ProgressBar { Style = Pecas.Estilo("Barra"), Value = pontos / 100.0, Margin = new Thickness(0, 8, 0, 8) });
        textos.Children.Add(Pecas.Texto("Aplica os ajustes recomendados abaixo. Tudo dá para desfazer. A nota mede quantos deles estão ligados, não o desempenho."));

        var aplicar = Pecas.Botao("Aplicar Boost", async () =>
        {
            var faltam = Boost.Recomendados.Where(o => !otimizador.Ligada(o)).ToList();
            if (faltam.Count == 0) { avisar("Tudo o que o Boost faz já está ligado."); return; }
            var dono = System.Windows.Application.Current.Windows.OfType<MainWindow>().First();
            if (!Dialogo.Perguntar(dono, "Aplicar o Boost?",
                    string.Join("\n", faltam.Select(o => "• " + o.Titulo)) + $"\n\n{faltam.Count} ajuste(s), costuma levar poucos segundos.", "Aplicar")) return;
            await Aplicar(dono, otimizador, faltam, avisar);
            recarregar();
        }, forte: true);
        var desfazer = Pecas.Botao("Desfazer", () =>
        {
            avisar($"{Boost.Desfazer(otimizador)} ajuste(s) voltaram como eram.");
            recarregar();
        });
        var botoes = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 12, 0, 0) };
        aplicar.Margin = new Thickness(0, 0, 10, 0);
        botoes.Children.Add(aplicar);
        botoes.Children.Add(desfazer);
        textos.Children.Add(botoes);
        return new Border { Style = Pecas.Estilo("CardBorder"), Margin = new Thickness(0, 14, 12, 0), Child = textos };
    }
}

public sealed class PaginaApps : System.Windows.Controls.UserControl
{
    private readonly List<(AppParaInstalar App, CheckBox Caixa)> _marcas = [];
    private readonly TextBlock _status = Pecas.Texto("Instalação pelo winget, da fonte oficial. Abre um Prompt para você acompanhar.");

    public PaginaApps()
    {
        var tudo = new StackPanel();
        tudo.Children.Add(Pecas.Titulo("Instalar e atualizar apps"));
        tudo.Children.Add(_status);
        var botoes = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0) };
        var instalar = Pecas.Botao("Instalar marcados", Instalar, forte: true);
        instalar.Margin = new Thickness(0, 0, 10, 0);
        botoes.Children.Add(instalar);
        botoes.Children.Add(Pecas.Botao("Atualizar todos", Atualizar));
        botoes.Margin = new Thickness(0, 10, 0, 14);
        tudo.Children.Add(botoes);
        tudo.Margin = new Thickness(0, 0, 12, 0);

        // Um cartão por categoria, no mesmo formato da tela de Ajustes.
        foreach (var grupo in Instalador.Catalogo.GroupBy(a => a.Grupo))
        {
            var cartao = new StackPanel();
            cartao.Children.Add(new TextBlock { Text = grupo.Key, Style = Pecas.Estilo("Label") });
            var grade = new WrapPanel();
            foreach (var app in grupo)
            {
                var caixa = new CheckBox { Content = app.Nome, Width = 210, Margin = new Thickness(0, 0, 0, 8), ToolTip = app.Id };
                _marcas.Add((app, caixa));
                grade.Children.Add(caixa);
            }
            cartao.Children.Add(grade);
            tudo.Children.Add(new Border { Style = Pecas.Estilo("CardBorder"), Margin = new Thickness(0, 0, 0, 12), Child = cartao });
        }
        Content = Pecas.Rolagem(tudo);
    }

    private bool _vendo;

    /// <summary>Marca e trava o que já está instalado. Roda a cada vez que a aba aparece.</summary>
    public async void Mostrar()
    {
        if (_vendo) return;
        _vendo = true;
        _status.Text = "Vendo o que já está instalado…";
        var instalados = await Instalador.Instalados();
        _vendo = false;
        if (instalados == null) { _status.Text = "Não consegui ver o que já está instalado. Dá para instalar mesmo assim."; return; }

        foreach (var (app, caixa) in _marcas)
        {
            bool tem = instalados.Contains(app.Id);
            if (tem) caixa.IsChecked = true;
            else if (!caixa.IsEnabled) caixa.IsChecked = false; // foi desinstalado desde a última vez
            caixa.IsEnabled = !tem;
            caixa.ToolTip = tem ? app.Id + " · já instalado" : app.Id;
        }
        int quantos = _marcas.Count(m => instalados.Contains(m.App.Id));
        _status.Text = $"{quantos} de {_marcas.Count} já instalados (marcados em cinza). Instalação pelo winget, num Prompt para você acompanhar.";
    }

    private void Instalar()
    {
        // Os já instalados ficam marcados e desligados: não entram.
        var escolhidos = _marcas.Where(m => m.Caixa is { IsChecked: true, IsEnabled: true }).Select(m => m.App).ToList();
        if (escolhidos.Count == 0) { _status.Text = "Marque o que quer instalar."; return; }
        Rodar(w => Instalador.ComandoInstalar(w, escolhidos),
              $"Instalar {escolhidos.Count} app(s)?", string.Join("\n", escolhidos.Select(a => "• " + a.Nome)), "Instalar");
    }

    private void Atualizar() =>
        Rodar(Instalador.ComandoAtualizar, "Atualizar todos os apps?",
              "O winget atualiza tudo o que ele reconhece. Feche os programas antes, porque alguns são reiniciados.", "Atualizar");

    private void Rodar(Func<string, string> comando, string titulo, string texto, string sim)
    {
        if (Instalador.Winget() is not { } winget) { _status.Text = "Não achei o winget. Instale o \"Instalador de Aplicativo\" pela Microsoft Store."; return; }
        if (!Dialogo.Perguntar(Window.GetWindow(this)!, titulo, texto, sim)) return;
        try { Reparos.Abrir(comando(winget), precisaAdmin: false); _status.Text = "Acompanhe no Prompt que abriu."; }
        catch (System.ComponentModel.Win32Exception e) { _status.Text = e.Message; }
    }
}

public sealed class PaginaFerramentas : System.Windows.Controls.UserControl
{
    private readonly TextBlock _status = Pecas.Texto("");
    private readonly TextBlock _rede = Pecas.Texto("Usa o servidor público da Cloudflare. Gasta algumas centenas de MB em internet rápida.");
    private readonly TextBlock _mouse = new() { Style = Pecas.Estilo("Big"), Text = "-- Hz" };
    private readonly TextBlock _mouseDica = Pecas.Texto("Clique em Medir e mova o mouse sem parar, em círculos.");
    private readonly TextBlock _monitor = Pecas.Texto("");
    private readonly DispatcherTimer _relogio = new() { Interval = TimeSpan.FromMilliseconds(250) };
    private HwndSource? _janela;
    private int _eventos, _restam;
    private long _marca;
    private double _pico;

    public PaginaFerramentas()
    {
        var tudo = new StackPanel();
        tudo.Children.Add(Pecas.Titulo("Reparo e testes"));
        tudo.Children.Add(_status);

        tudo.Children.Add(Pecas.Secao("Driver de vídeo"));
        var abrir = _abrirDriver = Pecas.Botao("Abrir página oficial", () => AbrirPagina(_paginaDoDriver));
        var conferir = Pecas.Botao("Verificar", () => _ = ConferirDriver());
        var botoesDoDriver = new StackPanel { Orientation = Orientation.Horizontal };
        conferir.Margin = new Thickness(0, 0, 8, 0);
        botoesDoDriver.Children.Add(conferir);
        botoesDoDriver.Children.Add(abrir);
        var linhaDoDriver = new DockPanel();
        DockPanel.SetDock(botoesDoDriver, Dock.Right);
        linhaDoDriver.Children.Add(botoesDoDriver);
        linhaDoDriver.Children.Add(_driver);
        _driver.Margin = new Thickness(0, 0, 12, 0);
        tudo.Children.Add(linhaDoDriver);

        tudo.Children.Add(Pecas.Secao("Reparo do Windows"));
        foreach (var r in Reparos.Todos)
        {
            var botao = Pecas.Botao("Executar", () =>
            {
                try { Reparos.Abrir(r.Comando, r.PrecisaAdmin); _status.Text = $"{r.Titulo}: acompanhe no Prompt que abriu."; }
                catch (System.ComponentModel.Win32Exception) { _status.Text = "Cancelado no pedido de administrador."; }
            });
            tudo.Children.Add(Pecas.Linha(r.Titulo, r.Descricao, botao));
        }

        tudo.Children.Add(Pecas.Secao("Velocidade da internet"));
        var testar = Pecas.Botao("Testar", () => { }, forte: true);
        testar.Click += async (_, _) =>
        {
            testar.IsEnabled = false;
            try
            {
                _rede.Text = "Medindo download…";
                double desce = await Velocidade.Medir(upload: false);
                _rede.Text = "Medindo upload…";
                double sobe = await Velocidade.Medir(upload: true);
                var ping = await Jogos.TestarRede();
                if (desce > 0 || sobe > 0)
                    new HistoricoDeRede().Anotar(new ResultadoDeRede(DateTime.Now, Math.Round(desce, 1), Math.Round(sobe, 1), Math.Round(ping.MediaMs)));
                _rede.Text = desce == 0 && sobe == 0 ? "Não consegui falar com o servidor de teste."
                    : $"Download {desce:0} Mbps · Upload {sobe:0} Mbps · Ping {ping.MediaMs:0} ms · perda {ping.PerdaPorcento}%";
            }
            finally { testar.IsEnabled = true; }
        };
        tudo.Children.Add(Pecas.Linha("Download, upload e ping", "", testar));
        tudo.Children.Add(_rede);

        tudo.Children.Add(Pecas.Secao("Taxa do mouse"));
        var medir = Pecas.Botao("Medir por 5 s", MedirMouse, forte: true);
        var cartao = new DockPanel();
        DockPanel.SetDock(medir, Dock.Right);
        cartao.Children.Add(medir);
        var mouse = new StackPanel();
        mouse.Children.Add(_mouse);
        mouse.Children.Add(_mouseDica);
        cartao.Children.Add(mouse);
        tudo.Children.Add(new Border { Style = Pecas.Estilo("CardBorder"), Margin = new Thickness(0, 4, 12, 0), Child = cartao });

        tudo.Children.Add(Pecas.Secao("Teste de movimento do monitor"));
        tudo.Children.Add(new TesteDeMovimento { Margin = new Thickness(0, 4, 12, 0) });

        tudo.Children.Add(Pecas.Secao("Monitor"));
        tudo.Children.Add(Pecas.Linha("Mais testes no testufo.com", "Abre o site no navegador.",
            Pecas.Botao("Abrir", () => Process.Start(new ProcessStartInfo(
                System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"),
                "https://www.testufo.com") { UseShellExecute = false })?.Dispose())));
        tudo.Children.Add(_monitor);
        _subir = Pecas.Botao("Usar o máximo", SubirMonitor, forte: true);
        _linhaSubir = Pecas.Linha("Subir os hertz do monitor", "Se a tela não aparecer, espere 15 segundos que volta sozinho.", _subir);
        tudo.Children.Add(_linhaSubir);

        tudo.Children.Add(Pecas.Secao("Subir a taxa do mouse"));
        tudo.Children.Add(Pecas.Texto("O Windows não muda isso: é pelo programa do fabricante ou por um botão no próprio mouse."));
        tudo.Children.Add(_marcas);

        Content = Pecas.Rolagem(tudo);
        _relogio.Tick += (_, _) => AtualizarMouse();
        Unloaded += (_, _) => PararMouse();
    }

    private readonly StackPanel _marcas = new();
    private readonly TextBlock _driver = Pecas.Texto("Clique em Verificar para consultar o fabricante.");
    private string _paginaDoDriver = Folga.Core.Driver.PaginaOficial("NVIDIA");
    private bool _conferiu;
    private System.Windows.Controls.Button? _abrirDriver;

    private async Task ConferirDriver()
    {
        _conferiu = true;
        _driver.Text = "Consultando o fabricante…";
        if (await App.ConferirDriver() is not var (instalado, situacao)) { _driver.Text = "Não achei a placa de vídeo."; return; }
        _paginaDoDriver = situacao.Pagina;
        if (_abrirDriver != null)
            _abrirDriver.Content = situacao.Pagina.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
                ? "Baixar do fabricante" : "Abrir página oficial";
        _driver.Text = $"{instalado.Placa} · versão {instalado.Versao}" +
                       (instalado.Data is { } d ? $" de {d:dd/MM/yyyy}" : "") + "\n" + situacao.Mensagem;
        _driver.Foreground = Pecas.Cor(situacao.Nova == true ? "Aviso" : "Muted");
    }

    private static void AbrirPagina(string endereco) =>
        Process.Start(new ProcessStartInfo(
            System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"),
            $"\"{endereco}\"") { UseShellExecute = false })?.Dispose();
    private System.Windows.Controls.Button _subir = null!;
    private Border _linhaSubir = null!;

    private void SubirMonitor()
    {
        var antes = Monitores.Principal();
        if (antes.Maximo <= antes.Atual + 1 || Window.GetWindow(this) is not { } dono) return;
        if (!Hertz.Aplicar(antes.Maximo, gravar: false)) { _status.Text = "O Windows recusou essa taxa."; return; }
        bool manter = false;
        try
        {
            manter = Dialogo.PerguntarComPrazo(dono, $"Manter {antes.Maximo} Hz?",
                "Se não responder em 15 segundos, volta para como estava.", "Manter", TimeSpan.FromSeconds(15));
            if (manter) manter = Hertz.Aplicar(antes.Maximo, gravar: true);
        }
        finally { if (!manter) Hertz.Restaurar(); }
        Mostrar();
        _status.Text = manter ? $"Monitor em {antes.Maximo} Hz." : $"Voltei para {antes.Atual} Hz.";
    }

    private void MostrarMarcas()
    {
        _marcas.Children.Clear();
        foreach (var marca in Hertz.Mouses())
        {
            if (marca.Winget is not { } id)
            {
                _marcas.Children.Add(Pecas.Texto($"Mouse USB {marca.Vid}: {marca.Nome}. Veja o programa ou o manual do fabricante."));
                continue;
            }
            _marcas.Children.Add(Pecas.Linha($"Mouse {marca.Nome}", "Instale o programa e escolha a taxa nele.",
                Pecas.Botao("Instalar programa", () =>
                {
                    if (Instalador.Winget() is not { } winget) { _status.Text = "Não achei o winget."; return; }
                    Reparos.Abrir($"\"{winget}\" install --id {id} --exact --source winget --accept-source-agreements --accept-package-agreements", precisaAdmin: false);
                })));
        }
    }

    public void Mostrar()
    {
        MostrarMarcas();
        if (!_conferiu && ((App)System.Windows.Application.Current).Config.UsarInternet) _ = ConferirDriver();
        var tela = Monitores.Principal();
        _linhaSubir.Visibility = tela.Maximo > tela.Atual + 1 ? Visibility.Visible : Visibility.Collapsed;
        var m = Monitores.Principal();
        _monitor.Text = m.Atual == 0 ? "" : $"Tela principal: {m.Largura}×{m.Altura} a {m.Atual} Hz" +
            (m.Maximo > m.Atual + 1 ? $". Ela aceita {m.Maximo} Hz: mude em Configurações > Tela > Configurações de vídeo avançadas." : " (o máximo nesta resolução).");
    }

    private void MedirMouse()
    {
        if (_janela != null || Window.GetWindow(this) is not { } w) return;
        _janela = HwndSource.FromHwnd(new WindowInteropHelper(w).Handle);
        _janela!.AddHook(Mensagem);
        Registrar(_janela.Handle, remover: false);
        (_eventos, _restam, _pico, _marca) = (0, 20, 0, Stopwatch.GetTimestamp());
        _mouseDica.Text = "Mova o mouse sem parar…";
        _relogio.Start();
    }

    // Só conta as mensagens: em 8000 Hz não dá para fazer mais que isso por evento.
    private IntPtr Mensagem(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool tratada)
    {
        if (msg == 0x00FF /* WM_INPUT */) _eventos++;
        return IntPtr.Zero;
    }

    private void AtualizarMouse()
    {
        double segundos = Stopwatch.GetElapsedTime(_marca).TotalSeconds;
        _pico = Math.Max(_pico, _eventos / segundos);
        (_eventos, _marca) = (0, Stopwatch.GetTimestamp());
        if (_pico > 20) _mouse.Text = $"{Monitores.TaxaDoMouse(_pico)} Hz";
        if (--_restam > 0) return;
        PararMouse();
        _mouseDica.Text = _pico > 20 ? $"Pico medido: {_pico:0} eventos por segundo." : "Não vi movimento. Tente de novo.";
    }

    private void PararMouse()
    {
        _relogio.Stop();
        if (_janela == null) return;
        Registrar(IntPtr.Zero, remover: true);
        _janela.RemoveHook(Mensagem);
        _janela = null;
    }

    private static void Registrar(IntPtr janela, bool remover)
    {
        var d = new[] { new Dispositivo { Pagina = 1, Uso = 2, Opcoes = remover ? 1u : 0u, Janela = janela } };
        RegisterRawInputDevices(d, 1, (uint)Marshal.SizeOf<Dispositivo>());
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Dispositivo { public ushort Pagina, Uso; public uint Opcoes; public IntPtr Janela; }

    [DllImport("user32.dll")] private static extern bool RegisterRawInputDevices(Dispositivo[] d, uint quantos, uint tamanho);
}

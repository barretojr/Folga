using System.Collections.ObjectModel;
using System.Windows;
using Folga.Core;

namespace Folga;

public sealed class LinhaApp(string chave, Action<LinhaApp> grupoMudou) : Notifica
{
    private string _nome = "", _detalhe = "", _ram = "", _reservada = "";
    private double _fracao;
    private bool _noGrupo;

    public string Chave { get; } = chave;
    public AppAberto App { get; set; } = null!;
    public string Nome { get => _nome; set => Mudar(ref _nome, value); }
    public string Detalhe { get => _detalhe; set => Mudar(ref _detalhe, value); }
    public string Ram { get => _ram; set => Mudar(ref _ram, value); }
    public string Reservada { get => _reservada; set => Mudar(ref _reservada, value); }
    public double Fracao { get => _fracao; set => Mudar(ref _fracao, value); }
    public bool NoGrupo { get => _noGrupo; set { if (Mudar(ref _noGrupo, value)) grupoMudou(this); } }
}

public partial class MainWindow
{
    private readonly ObservableCollection<LinhaApp> _linhas = [];
    private bool _lendo;

    private void IniciarMemoria() => ListaApps.ItemsSource = _linhas;

    private async Task AtualizarMemoriaAsync()
    {
        if (_lendo) return;
        _lendo = true;
        try
        {
            var (m, g) = await Task.Run(() => (Memoria.Ler(), Agrupador.Agrupar()));

            ResumoTopo.Text = $"RAM {m.FracaoUso:P0} · reservada {m.FracaoReservada:P0}";
            RamTexto.Text = $"{Formato.Bytes(m.EmUso)} / {Formato.Bytes(m.Total)}";
            RamBarra.Value = m.FracaoUso;
            RamLivre.Text = $"{Formato.Bytes(m.Disponivel)} disponíveis";
            ResTexto.Text = $"{Formato.Bytes(m.Reservada)} / {Formato.Bytes(m.LimiteReservada)}";
            ResBarra.Value = m.FracaoReservada;
            MemSistema.Text = $"Sistema, serviços e segurança (o Folga não mexe): {Formato.Bytes(g.SistemaPrivada)} de RAM própria. " +
                              "O resto do que está em uso é memória compartilhada, núcleo do Windows e drivers.";

            AtualizarLinhas(g.Apps);

            var grupo = _app.Config.Grupo.ToHashSet(StringComparer.OrdinalIgnoreCase);
            var abertos = g.Apps.Where(a => grupo.Contains(a.Chave)).ToList();
            GrupoTexto.Text = grupo.Count == 0
                ? "O grupo está vazio. Marque na lista os apps que ele deve fechar."
                : abertos.Count == 0
                ? "Nada do grupo está aberto."
                : $"{string.Join(", ", abertos.Select(a => a.Nome))}: {Formato.Bytes(abertos.Sum(a => a.Privada))} de RAM, " +
                  $"{Formato.Bytes(abertos.Sum(a => a.Reservada))} reservados.";
            BtnGrupo.IsEnabled = abertos.Count > 0;
            GrupoAtalho.Text = _app.AtalhoGrupoOk ? $"Atalho: {_app.Config.AtalhoGrupo}" : "Atalho indisponível (veja Ajustes).";
        }
        catch (Exception e) { MemStatus.Text = "Não consegui ler a memória: " + e.Message; }
        finally { _lendo = false; }
    }

    private void AtualizarLinhas(List<AppAberto> apps)
    {
        var porChave = _linhas.ToDictionary(l => l.Chave);
        long maior = apps.Count > 0 ? Math.Max(1, apps[0].Privada) : 1;
        var grupo = _app.Config.Grupo.ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var velha in _linhas.Where(l => apps.All(a => a.Chave != l.Chave)).ToList()) _linhas.Remove(velha);

        // Com o mouse em cima da lista, as linhas não trocam de lugar: evita fechar o app errado.
        bool reordenar = !ListaApps.IsMouseOver;
        for (int i = 0; i < apps.Count; i++)
        {
            var a = apps[i];
            if (!porChave.TryGetValue(a.Chave, out var l))
            {
                l = new LinhaApp(a.Chave, GrupoDaLinhaMudou) { NoGrupo = grupo.Contains(a.Chave) };
                _linhas.Insert(Math.Min(i, _linhas.Count), l);
            }
            else if (reordenar)
            {
                int de = _linhas.IndexOf(l), para = Math.Min(i, _linhas.Count - 1);
                if (de != para) _linhas.Move(de, para);
            }
            l.App = a;
            l.Nome = a.Nome;
            l.NoGrupo = grupo.Contains(a.Chave);
            l.Fracao = (double)a.Privada / maior;
            l.Ram = Formato.Bytes(a.Privada);
            l.Reservada = Formato.Bytes(a.Reservada);
            l.Detalhe = (a.Processos.Count == 1 ? "1 processo" : $"{a.Processos.Count} processos") +
                        (a.Loja != null ? $" · launcher da {a.Loja.Nome}" : "");
        }
    }

    private void GrupoDaLinhaMudou(LinhaApp l) => DefinirNoGrupo(l.Chave, l.NoGrupo);

    private void DefinirNoGrupo(string chave, bool dentro)
    {
        bool estava = _app.Config.Grupo.Contains(chave, StringComparer.OrdinalIgnoreCase);
        if (estava == dentro) return;
        if (dentro) _app.Config.Grupo.Add(chave);
        else _app.Config.Grupo.RemoveAll(c => c.Equals(chave, StringComparison.OrdinalIgnoreCase));
        _app.Config.Salvar();
    }

    private async void FecharApp_Click(object sender, RoutedEventArgs e)
    {
        if (ItemDe<LinhaApp>(sender) is not { } linha) return;
        var app = linha.App;
        var botao = (System.Windows.Controls.Button)sender;
        botao.IsEnabled = false;
        MemStatus.Text = $"Fechando {app.Nome}…";
        try
        {
            // Launcher escondido: encerra direto. App comum: pede para fechar, como o X da janela.
            var modo = app.Loja != null ? Forcar.Sempre : Forcar.Nunca;
            var r = await Task.Run(() => Fechador.FecharAsync(app, modo, TimeSpan.FromSeconds(6)));

            if (r.Desfecho == Desfecho.ContinuaAberto && modo == Forcar.Nunca &&
                Confirmar($"{app.Nome} não fechou sozinho", "Encerrar à força? O que não foi salvo se perde.", "Encerrar"))
                r = await Task.Run(() => Fechador.FecharAsync(app, Forcar.Sempre, TimeSpan.FromSeconds(1)));

            MemStatus.Text = r.Desfecho == Desfecho.Fechado ? $"{app.Nome} fechado." : $"{app.Nome} continua aberto: {r.Motivo}.";
        }
        catch (Exception ex) { MemStatus.Text = $"Não consegui fechar {app.Nome}: {ex.Message}"; }
        finally { botao.IsEnabled = true; }
        await AtualizarMemoriaAsync();
    }

    private async void FecharGrupo_Click(object sender, RoutedEventArgs e)
    {
        BtnGrupo.IsEnabled = false;
        MemStatus.Text = "Fechando o grupo…";
        MemStatus.Text = await _app.FecharGrupoAsync(avisar: false);
        await AtualizarMemoriaAsync();
    }
}

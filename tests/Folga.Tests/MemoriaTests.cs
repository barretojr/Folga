using System.Diagnostics;
using Folga.Core;

namespace Folga.Tests;

public class MemoriaTests
{
    [Fact]
    public void LeituraDaMemoriaFazSentido()
    {
        var m = Memoria.Ler();
        Assert.True(m.Total > 1L << 30);
        Assert.InRange(m.Disponivel, 1, m.Total);
        Assert.InRange(m.Reservada, 1, m.LimiteReservada);
    }

    [Fact]
    public void ListaDeProcessosBateComODotNet()
    {
        using var eu = Process.GetCurrentProcess();
        var p = Processos.Listar().Single(x => x.Id == Environment.ProcessId);
        eu.Refresh();

        Assert.Equal(eu.ProcessName, p.Nome, ignoreCase: true);
        Assert.Equal(eu.SessionId, p.Sessao);
        Assert.InRange(p.Reservada, eu.PrivateMemorySize64 / 2, eu.PrivateMemorySize64 * 2);
        Assert.InRange(p.Privada, 1, eu.WorkingSet64 * 2);
        Assert.True(p.IdPai > 0);
        Assert.Equal(eu.StartTime.ToFileTimeUtc(), p.CriadoEm);
    }

    private static Processo P(int id, string imagem, int pai = 1, long mem = 100, int sessao = 1) =>
        new(id, pai, sessao, imagem, mem, mem, id);

    private static readonly Loja LojaA = new("A", @"C:\LojaA", [@"C:\LojaA\biblioteca"]);

    [Fact]
    public void SoDizQueVoltouQuandoNenhumProcessoOriginalSobrou()
    {
        var app = new AppAberto { Chave = "a", Nome = "A" };
        app.Processos.AddRange([P(10, "a.exe"), P(11, "a.exe")]);

        Assert.True(Fechador.Voltou(app, [P(20, "a.exe")]));
        Assert.False(Fechador.Voltou(app, [P(11, "a.exe"), P(20, "a.exe")]));
        Assert.False(Fechador.Voltou(app, []));
    }

    [Fact]
    public void AgrupaPeloProgramaEContaWebViewNoDono()
    {
        var lista = new[]
        {
            P(10, "launcher.exe"), P(11, "ajudante.exe", 10), P(12, "jogo.exe", 10), P(13, "outro.exe", 10),
            P(20, "MeuApp.exe"), P(21, "msedgewebview2.exe", 20), P(22, "msedgewebview2.exe", 21),
            P(30, "SearchHost.exe"), P(31, "msedgewebview2.exe", 30),
            P(40, "svchost.exe"), P(41, "servico.exe", sessao: 0), P(50, "Folga.exe"),
        };
        var caminhos = new Dictionary<int, string>
        {
            [10] = @"C:\LojaA\launcher.exe",
            [11] = @"C:\LojaA\bin\ajudante.exe",
            [12] = @"C:\LojaA\biblioteca\Jogo\jogo.exe",
            [13] = @"C:\Outro\outro.exe",
        };

        var g = Agrupador.Agrupar(lista, sessao: 1, proprio: 50, _ => null,
                                  p => caminhos.GetValueOrDefault(p.Id), new Biblioteca([LojaA], []));

        Assert.Equal(["jogo", "launcher", "meuapp", "outro"], g.Apps.Select(a => a.Chave).Order());
        Assert.Equal(300, g.Apps.Single(a => a.Chave == "meuapp").Privada);
        Assert.Equal(200, g.Apps.Single(a => a.Chave == "launcher").Privada);
        Assert.Equal("A", g.Apps.Single(a => a.Chave == "launcher").Loja?.Nome);
        Assert.All(g.Apps.Where(a => a.Chave != "launcher"), a => Assert.Null(a.Loja));
        Assert.Equal(500, g.SistemaPrivada);
    }

    [Fact]
    public void JogoAbertoImpedeFecharSoOLauncherDaLojaDele()
    {
        var lojaB = new Loja("B", @"C:\LojaB", []);
        var biblioteca = new Biblioteca([LojaA, lojaB], [new Jogo("B", "Corrida", @"D:\Jogos\Corrida", null)]);
        string[] Executaveis(Jogo _) => ["corrida-win64"];

        Assert.Equal("corrida", Fechador.JogoAberto(lojaB, [P(7, "corrida.exe")], _ => @"D:\Jogos\Corrida\corrida.exe", biblioteca, Executaveis));
        Assert.Equal("corrida-win64", Fechador.JogoAberto(lojaB, [P(7, "corrida-win64.exe")], _ => null, biblioteca, Executaveis));
        Assert.Null(Fechador.JogoAberto(lojaB, [P(7, "launcher.exe")], _ => @"C:\LojaB\launcher.exe", biblioteca, Executaveis));
        Assert.Null(Fechador.JogoAberto(LojaA, [P(7, "corrida.exe")], _ => @"D:\Jogos\Corrida\corrida.exe", biblioteca, Executaveis));
        Assert.Equal("solto", Fechador.JogoAberto(LojaA, [P(7, "solto.exe")], _ => @"C:\LojaA\biblioteca\X\solto.exe", biblioteca, Executaveis));
        Assert.Null(Fechador.JogoAberto(null, [P(7, "corrida-win64.exe")], _ => null, biblioteca, Executaveis));
    }

    /// <summary>
    /// Janela de verdade num processo descartável (cópia do PowerShell com nome único).
    /// "recusa" imita um app perguntando se quer salvar: ele ignora o pedido de fechar.
    /// </summary>
    [Theory]
    [InlineData(false, Desfecho.Fechado)]
    [InlineData(true, Desfecho.ContinuaAberto)]
    [Trait("Categoria", "Janela")]
    public async Task AppComJanelaFechaPeloPedidoENuncaEMortoSePedirConfirmacao(bool recusa, Desfecho esperado)
    {
        using var c = new Caixa();
        string nome = "folga-janela-" + Guid.NewGuid().ToString("N")[..8];
        string exe = Path.Combine(c.Raiz, nome + ".exe");
        File.Copy(Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"), exe);
        string script = "Add-Type -AssemblyName System.Windows.Forms; $f = New-Object Windows.Forms.Form; " +
                        "$f.Text = 'teste do Folga'; $f.WindowState = 'Minimized'; " +
                        (recusa ? "$f.add_FormClosing({ param($s, $e) $e.Cancel = $true }); " : "") +
                        "[Windows.Forms.Application]::Run($f)";
        var inicio = new ProcessStartInfo(exe) { CreateNoWindow = true, UseShellExecute = false };
        foreach (var a in new[] { "-NoProfile", "-NonInteractive", "-Command", script }) inicio.ArgumentList.Add(a);

        using var alvo = Process.Start(inicio)!;
        try
        {
            var relogio = Stopwatch.StartNew();
            while (alvo.MainWindowHandle == IntPtr.Zero && relogio.Elapsed < TimeSpan.FromSeconds(30))
            {
                await Task.Delay(200);
                alvo.Refresh();
            }
            Assert.NotEqual(IntPtr.Zero, alvo.MainWindowHandle);

            var app = new AppAberto { Chave = nome, Nome = nome };
            app.Processos.Add(Processos.Listar().Single(p => p.Id == alvo.Id));

            // SemJanela é o modo mais agressivo que um app comum recebe pelo grupo.
            var r = await Fechador.FecharAsync(app, Forcar.SemJanela, TimeSpan.FromSeconds(4));

            Assert.Equal(esperado, r.Desfecho);
            Assert.Equal(!recusa, alvo.WaitForExit(3000));
        }
        finally
        {
            if (!alvo.HasExited) alvo.Kill();
            alvo.WaitForExit(5000);
        }
    }

    /// <summary>Fecha um alvo descartável: uma cópia do ping com nome único, para nunca atingir um app real.</summary>
    [Fact]
    public async Task FechaSoQuandoMandaForcar()
    {
        using var c = new Caixa();
        string nome = "folga-alvo-" + Guid.NewGuid().ToString("N")[..8];
        string exe = Path.Combine(c.Raiz, nome + ".exe");
        File.Copy(Path.Combine(Environment.SystemDirectory, "PING.EXE"), exe);
        using var alvo = Process.Start(new ProcessStartInfo(exe, "-t 127.0.0.1")
        { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true })!;
        try
        {
            var app = new AppAberto { Chave = nome, Nome = nome };
            app.Processos.Add(Processos.Listar().Single(p => p.Id == alvo.Id));

            var educado = await Fechador.FecharAsync(app, Forcar.Nunca, TimeSpan.FromMilliseconds(600));
            Assert.Equal(Desfecho.ContinuaAberto, educado.Desfecho);
            Assert.False(alvo.HasExited);

            var forcado = await Fechador.FecharAsync(app, Forcar.SemJanela, TimeSpan.FromMilliseconds(600));
            Assert.Equal(Desfecho.Fechado, forcado.Desfecho);
            Assert.True(alvo.WaitForExit(5000));
        }
        finally
        {
            if (!alvo.HasExited) alvo.Kill();
            alvo.WaitForExit(5000);
        }
    }
}

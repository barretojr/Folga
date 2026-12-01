using System.Windows.Threading;
using Folga.Core;

namespace Folga;

public partial class App
{
    private DispatcherTimer? _relogioDaIa;

    public HistoricoDeIa HistoricoDeIa { get; } = new();
    public string? IaPensando { get; private set; }
    public event Action? IaMudou;

    public void LigarIa()
    {
        _relogioDaIa = new DispatcherTimer { Interval = TimeSpan.FromMinutes(5) };
        _relogioDaIa.Tick += async (_, _) => await IaSozinha();
        _relogioDaIa.Start();
    }

    private async Task IaSozinha()
    {
        if (IaPensando != null || !Config.UsarInternet || !HistoricoDeIa.PodeSozinha(HistoricoDeIa.Ler(), Config, DateTime.Now, depoisDePartida: false)) return;
        await PerguntarIaAsync(RelatorioParaIa.FocoDe("geral"), avisar: true);
    }

    private async Task IaDepoisDaPartida()
    {
        if (IaPensando != null || !HistoricoDeIa.PodeSozinha(HistoricoDeIa.Ler(), Config, DateTime.Now, depoisDePartida: true)) return;
        await PerguntarIaAsync(RelatorioParaIa.FocoDe("jogos"), avisar: true);
    }

    public async Task PerguntarIaAsync(Foco foco, string extra = "", string? titulo = null, bool avisar = false)
    {
        if (IaPensando != null || !Config.IaLigada) return;
        IaPensando = titulo ?? foco.Nome;
        IaMudou?.Invoke();
        try
        {
            string modelo = Config.IaModelo;
            string texto = await Task.Run(() => RelatorioParaIa.Montar(RetratoDoPc.Ler(), foco));
            if (extra.Length > 0) texto += "\n" + Falhas.Limpar(extra);
            var pedido = new PedidoDeIa(foco.Id, titulo ?? foco.Nome, modelo, texto);
            var resposta = await PonteDeIa.Perguntar(pedido, Environment.ProcessPath!);
            HistoricoDeIa.Anotar(resposta);
            if (avisar && resposta.Ok) _bandeja?.Avisar("Análise da IA pronta", "Veja na aba Assistente do Folga.");
        }
        catch (Exception e)
        {
            Falhas.Registrar(e, "assistente de IA", Contexto());
            HistoricoDeIa.Anotar(Ia.Falha(new PedidoDeIa(foco.Id, titulo ?? foco.Nome, Config.IaModelo, ""), e.Message));
        }
        finally
        {
            IaPensando = null;
            IaMudou?.Invoke();
        }
    }

    public async Task<string> ConectarAsIas()
    {
        var comando = ConexaoComIa.ComandoPara(Environment.ProcessPath!);
        var feitas = new List<string>();
        var falhas = new List<string>();
        foreach (var cliente in ConexaoComIa.Clientes().Where(ConexaoComIa.Instalado))
        {
            string? erro = cliente.Formato == FormatoDeIa.Comando
                ? await PonteDeIa.ConectarClaudeCode(Environment.ProcessPath!)
                : ConexaoComIa.Conectar(cliente, comando);
            if (erro == null) feitas.Add(cliente.Nome);
            else falhas.Add($"{cliente.Nome}: {erro}");
        }
        string resumo = feitas.Count > 0 ? "Conectado: " + string.Join(", ", feitas) + "." : "Nenhuma IA conectada.";
        return falhas.Count > 0 ? resumo + "\n" + string.Join("\n", falhas) : resumo;
    }
}

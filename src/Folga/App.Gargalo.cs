using System.Windows.Threading;
using Folga.Core;

namespace Folga;

public partial class App
{
    private const int MaximoDeSegundosGravados = 4 * 60 * 60;

    private DispatcherTimer? _relogioDoGargalo;
    private Medicao? _medicao;
    private DateTime _inicioDaMedicao;
    private bool _amostrando;

    public bool MedindoGargalo => _medicao != null;
    public bool Gravando { get; private set; }
    public IReadOnlyList<Amostra> AmostrasDoGargalo => _medicao?.Principais ?? [];
    public Diagnostico? UltimoGargalo { get; private set; }
    public string AvisoDoGargalo { get; private set; } = "";
    public Partidas Partidas { get; } = new();

    public void MedirGargalo(bool gravar = false)
    {
        if (_medicao != null) return;
        _medicao = new Medicao();
        (Gravando, UltimoGargalo, AvisoDoGargalo, _inicioDaMedicao) = (gravar, null, "", DateTime.Now);
        if (_relogioDoGargalo == null)
        {
            _relogioDoGargalo = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _relogioDoGargalo.Tick += async (_, _) => await Amostrar();
        }
        _relogioDoGargalo.Start();
    }

    public void TerminarGargalo()
    {
        if (_medicao is not { } medicao) return;
        _relogioDoGargalo?.Stop();
        (_medicao, Gravando) = (null, false);
        int hertz = Monitores.Principal().Atual;
        var amostras = medicao.Principais;
        UltimoGargalo = Gargalo.Avaliar(amostras, hertz);
        if (UltimoGargalo == null)
        {
            AvisoDoGargalo = $"Foram só {amostras.Count} s de jogo. São precisos pelo menos {Gargalo.MinimoDeSegundos} s para concluir algo.";
            return;
        }
        var guardada = Partidas.Guardar(amostras, UltimoGargalo, _inicioDaMedicao, hertz);
        AvisoDoGargalo = guardada == null ? "Não consegui salvar a gravação." : "";
        if (guardada != null) _ = IaDepoisDaPartida();
    }

    public void AlternarGravacao()
    {
        if (!Environment.IsPrivilegedProcess)
        {
            _bandeja?.Avisar("Gravação", "Abra o Folga como administrador para gravar a partida.");
            return;
        }
        if (_medicao == null)
        {
            MedirGargalo(gravar: true);
            _bandeja?.Avisar("Gravando a partida", $"Para encerrar, use {Config.AtalhoGravar} ou a aba Sensores.");
            return;
        }
        TerminarGargalo();
        _bandeja?.Avisar("Gravação encerrada",
            UltimoGargalo is { } d ? d.Conclusoes[0].Titulo + ". Veja em Sensores." : AvisoDoGargalo);
    }

    private async Task Amostrar()
    {
        if (_amostrando || _medicao is not { } medicao) return;
        _amostrando = true;
        try
        {
            var amostra = await Task.Run(() =>
            {
                if (Quadros.PrimeiroPlano() is not { } fps) return null;
                var (resumo, tudo) = Sensores.Ler();
                return Gargalo.Amostrar(fps, resumo, tudo, Memoria.Ler().FracaoUso);
            });
            if (amostra == null || medicao != _medicao) return;
            medicao.Adicionar(amostra);
            if (medicao.Principais.Count < (Gravando ? MaximoDeSegundosGravados : Gargalo.SegundosIdeais)) return;
            TerminarGargalo();
            if (UltimoGargalo is { } pronto) _bandeja?.Avisar("Medição pronta", pronto.Conclusoes[0].Titulo + ". Veja em Sensores.");
        }
        catch (Exception e)
        {
            Falhas.Registrar(e, "medição do gargalo", Contexto());
            _relogioDoGargalo?.Stop();
            (_medicao, Gravando) = (null, false);
            AvisoDoGargalo = "A medição parou: " + e.Message;
        }
        finally { _amostrando = false; }
    }
}

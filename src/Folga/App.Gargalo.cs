using System.Windows.Threading;
using Folga.Core;

namespace Folga;

public partial class App
{
    private DispatcherTimer? _relogioDoGargalo;
    private Medicao? _medicao;
    private bool _amostrando;

    public bool MedindoGargalo => _medicao != null;
    public IReadOnlyList<Amostra> AmostrasDoGargalo => _medicao?.Principais ?? [];
    public Diagnostico? UltimoGargalo { get; private set; }
    public string AvisoDoGargalo { get; private set; } = "";

    public void MedirGargalo()
    {
        if (_medicao != null) return;
        _medicao = new Medicao();
        (UltimoGargalo, AvisoDoGargalo) = (null, "");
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
        _medicao = null;
        UltimoGargalo = Gargalo.Avaliar(medicao.Principais, Monitores.Principal().Atual);
        AvisoDoGargalo = UltimoGargalo != null ? ""
            : $"Foram só {medicao.Principais.Count} s de jogo. São precisos pelo menos {Gargalo.MinimoDeSegundos} s para concluir algo.";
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
            if (medicao.Principais.Count < Gargalo.SegundosIdeais) return;
            TerminarGargalo();
            if (UltimoGargalo is { } pronto) _bandeja?.Avisar("Medição pronta", pronto.Conclusoes[0].Titulo + ". Veja em Sensores.");
        }
        catch (Exception e)
        {
            Falhas.Registrar(e, "medição do gargalo", Contexto());
            _relogioDoGargalo?.Stop();
            _medicao = null;
            AvisoDoGargalo = "A medição parou: " + e.Message;
        }
        finally { _amostrando = false; }
    }
}

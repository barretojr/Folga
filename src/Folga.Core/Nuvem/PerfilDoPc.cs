namespace Folga.Core;

/// <summary>O que a pessoa leva de um PC para outro. Peças, grupo de apps, jogos e histórico ficam de fora.</summary>
public sealed class PerfilDoPc
{
    public List<string>? Otimizacoes { get; set; }
    public Dictionary<string, string>? Atalhos { get; set; }
    public List<string>? ItensDoOverlay { get; set; }
    public int TamanhoDoOverlay { get; set; }
    public int FormatoDoOverlay { get; set; }
    public int CantoDoOverlay { get; set; }
    public int OpacidadeDoOverlay { get; set; }
    public List<BlocoDoPainel>? BlocosDoPainel { get; set; }
    public bool ModoJogoAoJogar { get; set; }
    public bool AvisarMemoria { get; set; }

    public static PerfilDoPc De(Config c, IEnumerable<string> otimizacoesLigadas) => new()
    {
        Otimizacoes = [.. otimizacoesLigadas],
        Atalhos = AtalhosDoApp.Acoes.ToDictionary(a => a.Id, a => a.Ler(c)),
        ItensDoOverlay = [.. c.ItensDoOverlay],
        TamanhoDoOverlay = c.TamanhoDoOverlay,
        FormatoDoOverlay = c.FormatoDoOverlay,
        CantoDoOverlay = c.CantoDoOverlay,
        OpacidadeDoOverlay = c.OpacidadeDoOverlay,
        BlocosDoPainel = [.. c.BlocosDoPainel],
        ModoJogoAoJogar = c.ModoJogoAoJogar,
        AvisarMemoria = c.AvisarMemoria,
    };

    /// <summary>Só as otimizações que este Folga conhece: o servidor não consegue pedir outra coisa.</summary>
    public IEnumerable<Otimizacao> OtimizacoesConhecidas() => Otimizador.Todas.Where(o => Otimizacoes?.Contains(o.Id) == true);

    /// <summary>Preferências do app. Valor fora do que a tela aceita é ignorado.</summary>
    public void AplicarPreferencias(Config c)
    {
        foreach (var acao in AtalhosDoApp.Acoes)
            if (Atalhos != null && Atalhos.TryGetValue(acao.Id, out var texto) && (texto == "" || Atalho.Tentar(texto, out _)))
                acao.Guardar(c, texto);

        var itens = ItensDoOverlay?.Where(i => Overlay.Itens.Any(o => o.Id == i)).Distinct().ToList();
        if (itens is { Count: > 0 }) c.ItensDoOverlay = itens;
        if (Overlay.Tamanhos.Any(t => t.Id == TamanhoDoOverlay)) c.TamanhoDoOverlay = TamanhoDoOverlay;
        if (FormatoDoOverlay >= 0 && FormatoDoOverlay < Overlay.Formatos.Length) c.FormatoDoOverlay = FormatoDoOverlay;
        if (CantoDoOverlay >= 0 && CantoDoOverlay < Overlay.Cantos.Length) c.CantoDoOverlay = CantoDoOverlay;
        if (Overlay.Fundos.Contains(OpacidadeDoOverlay)) c.OpacidadeDoOverlay = OpacidadeDoOverlay;

        var blocos = BlocosDoPainel?.Where(b => b is { Medida: not null, Cor: not null } &&
                                                Painel.Achar(b.Medida) != null && Painel.Estilos.Contains(b.Estilo)).Take(24).ToList();
        if (blocos is { Count: > 0 }) c.BlocosDoPainel = blocos;
        (c.ModoJogoAoJogar, c.AvisarMemoria) = (ModoJogoAoJogar, AvisarMemoria);
    }
}

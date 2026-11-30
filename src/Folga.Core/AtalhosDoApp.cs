namespace Folga.Core;

public sealed record AcaoComAtalho(string Id, string Nome, string Detalhe, string Padrao, Func<Config, string> Ler, Action<Config, string> Guardar);

public static class AtalhosDoApp
{
    public static readonly AcaoComAtalho[] Acoes =
    [
        new("painel", "Abrir o Folga", "Mostra a janela de qualquer lugar.", "Ctrl+Alt+F9",
            c => c.AtalhoPainel, (c, v) => c.AtalhoPainel = v),
        new("grupo", "Fechar o grupo", "Fecha os apps marcados sem pedir confirmação.", "Ctrl+Alt+F10",
            c => c.AtalhoGrupo, (c, v) => c.AtalhoGrupo = v),
        new("monitor", "Overlay do jogo", "Mostra ou esconde FPS e uso do PC por cima do jogo.", "Ctrl+Alt+F11",
            c => c.AtalhoMonitor, (c, v) => c.AtalhoMonitor = v),
        new("gravar", "Gravar a partida", "Começa ou encerra a gravação do desempenho. Precisa de administrador.", "Ctrl+Alt+F8",
            c => c.AtalhoGravar, (c, v) => c.AtalhoGravar = v),
    ];

    public static AcaoComAtalho? QuemUsa(Config config, string combinacao, string exceto) =>
        combinacao.Length == 0 ? null
        : Acoes.FirstOrDefault(a => a.Id != exceto && string.Equals(a.Ler(config), combinacao, StringComparison.OrdinalIgnoreCase));
}

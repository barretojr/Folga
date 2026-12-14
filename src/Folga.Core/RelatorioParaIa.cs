using System.Text;

namespace Folga.Core;

public sealed record Foco(string Id, string Nome, string Pedido, Assunto? Assunto);

public sealed record SecaoDoRelatorio(string Id, string Titulo, Func<RetratoDoPc, string> Escrever);

public static class RelatorioParaIa
{
    public static readonly Foco[] Focos =
    [
        new("geral", "Geral", "Analise meu PC e diga o que melhorar primeiro.", null),
        new("jogos", "Jogos", "Quero meus jogos rodando melhor. O que está segurando?", Core.Assunto.Jogos),
        new("espaco", "Espaço em disco", "Preciso de espaço. Por onde começo?", Core.Assunto.Espaco),
        new("internet", "Internet", "Minha internet parece ruim. O que dá para ver?", Core.Assunto.Internet),
    ];

    public const string FocoPecas = "pecas";

    private static readonly Foco Pecas = new(FocoPecas, "Combinação de peças", "Qual a melhor combinação de processador e placa de vídeo para mim? Vale trocar alguma peça?", null);

    private const string ComoResponderPecas =
        """
        ## Como responder
        - Em português, direto, no máximo 160 palavras.
          **Resumo:** uma frase dizendo se este par está equilibrado.
          **Melhor combinação:** o par de processador e placa de vídeo da lista abaixo que mais combina, e por quê (use as notas de um núcleo, de todos os núcleos e os TFLOPS).
          **Vale trocar?** uma peça só, a que mais melhora jogos, ou diga que não vale.
        - Use só as peças e números da lista. Não invente preço, FPS nem ganho em porcentagem.
        - Índice de jogos pesa mais que nota de benchmark: o processador de um núcleo forte e cache grande ganha em jogo, e os núcleos extras só ajudam em programas pesados.
        - Não rode comandos nem mude arquivos.
        """;

    public const string ComoResponder =
        """
        ## Como responder
        - Em português, direto, no máximo 200 palavras, neste formato:
          **Resumo:** uma frase.
          Tabela com no máximo 5 linhas: Prioridade | Problema | O que fazer | O que melhora
          **Cuidado:** só se houver.
          **Comece por aqui:** uma ação só.
        - A lista "Problemas" já foi conferida pelo Folga: use a ordem e o caminho que ela dá. Se estiver vazia, diga que não há nada urgente.
        - Não invente medida, FPS nem ganho em porcentagem. O que faltar, diga como conseguir (veja "Falta saber").
        - Não sugira desligar antivírus, Windows Update ou paginação, limpador de registro nem programa "otimizador".
        - Não rode comandos nem mude arquivos sem a pessoa pedir.
        - Estes dados bastam. Só peça mais se a pergunta for sobre algo que não está aqui.
        """;

    public static readonly SecaoDoRelatorio[] Secoes =
    [
        new("pc", "Peças", Pc),
        new("uso_agora", "Uso agora", Uso),
        new("armazenamento", "Espaço", Armazenamento),
        new("inicializacao", "Abre com o Windows", Inicio),
        new("jogos", "Jogos", JogosEDesempenho),
        new("rede", "Rede", Rede),
        new("otimizacoes", "Ajustes do Windows", Ajustes),
    ];

    public static Foco FocoDe(string id) => id == FocoPecas ? Pecas : Focos.FirstOrDefault(f => f.Id == id) ?? Focos[0];

    public static int TokensAproximados(string texto) => (int)Math.Ceiling(texto.Length / 3.5);

    public static string Montar(RetratoDoPc retrato, Foco foco)
    {
        var t = new StringBuilder();
        t.Append($"# Diagnóstico do PC pelo Folga: {foco.Nome.ToLowerInvariant()} ({retrato.Agora:dd/MM/yyyy HH:mm})\n\n");
        if (foco.Id == FocoPecas)
            return Core.Falhas.Limpar(t.Append($"Pedido: {foco.Pedido}\n\n{ComoResponderPecas.ReplaceLineEndings("\n")}\n\n").Append(Detalhe(retrato with { Jogos = [] }, "pc")).ToString());
        t.Append($"Pedido: {foco.Pedido}\n\n{ComoResponder.ReplaceLineEndings("\n")}\n\n## Problemas\n");

        var problemas = AnaliseDoPc.Problemas(retrato).Where(p => foco.Assunto == null || p.Assunto == foco.Assunto).ToList();
        if (problemas.Count == 0) t.Append("Nenhum encontrado nestes dados.\n");
        for (int i = 0; i < problemas.Count; i++)
        {
            var p = problemas[i];
            t.Append($"{i + 1}. [{Nome(p.Gravidade)}] {p.Titulo}. Visto: {p.Evidencia}. Fazer: {p.Solucao}");
            if (p.Cuidado.Length > 0) t.Append($" Cuidado: {p.Cuidado}");
            t.Append('\n');
        }

        var certo = AnaliseDoPc.JaEstaCerto(retrato, foco.Assunto);
        if (certo.Count > 0) t.Append($"\n## Já está certo (não sugira)\n{string.Join("; ", certo)}.\n");

        var falta = AnaliseDoPc.FaltaSaber(retrato, foco.Assunto);
        if (falta.Count > 0) t.Append("\n## Falta saber\n" + string.Join("", falta.Select(f => $"- {f}\n")));

        string[] secoes = foco.Assunto switch
        {
            Core.Assunto.Jogos => ["pc", "uso_agora", "jogos"],
            Core.Assunto.Espaco => ["armazenamento"],
            Core.Assunto.Internet => ["rede"],
            _ => ["pc", "uso_agora", "armazenamento"],
        };
        var curto = retrato with { Jogos = retrato.Jogos.Count > 0 ? [$"{retrato.Jogos.Count} jogos (nomes em detalhes)"] : [] };
        foreach (var id in secoes) t.Append('\n').Append(Detalhe(curto, id));
        return Core.Falhas.Limpar(t.ToString());
    }

    public static string Detalhe(RetratoDoPc retrato, string id)
    {
        var secao = Secoes.First(s => s.Id == id);
        string texto = secao.Escrever(retrato).Trim();
        return Core.Falhas.Limpar($"## {secao.Titulo}\n{(texto.Length == 0 ? "Sem dados." : texto)}\n");
    }

    private static string Nome(Gravidade g) => g switch { Gravidade.Alta => "alta", Gravidade.Media => "média", _ => "baixa" };

    private static string Linhas(IEnumerable<string> linhas) => string.Join("\n", linhas.Where(l => l.Length > 0));

    private static string Pc(RetratoDoPc r) => Linhas(
    [
        $"- {r.Windows}",
        $"- CPU: {r.Processador}",
        $"- GPU: {r.Placa} {Formato.Bytes(r.Vram)}{(r.Driver is { } d ? $", driver {d.Versao}{(d.Data is { } q ? $" ({q:MM/yyyy})" : "")}" : "")}",
        $"- RAM: {Formato.Bytes(r.Ram)}{(r.Pentes.Count > 0 ? $" em {r.Pentes.Count} pente(s) a {string.Join("/", r.Pentes.Select(p => p.Mhz).Distinct())} MHz" : "")}",
        r.Telas.Count > 0 ? "- Monitores: " + string.Join("; ", r.Telas.Select(t => $"{t.Largura}x{t.Altura} {t.Hertz} Hz (máx. {t.HertzMaximo})")) : "",
        r.Discos.Count > 0 ? "- Discos: " + string.Join("; ", r.Discos.Select(d => $"{d.Tipo} {Formato.Bytes(d.Bytes)}")) : "",
    ]);

    private static string Uso(RetratoDoPc r)
    {
        var s = r.Sensores;
        string V(float? v, string unidade) => v is { } x ? $"{x:0}{unidade}" : "?";
        return Linhas(
        [
            $"- CPU {V(s.CpuUso, "%")} a {V(s.CpuTemp, " °C")}; GPU {V(s.GpuUso, "%")} a {V(s.GpuTemp, " °C")}",
            $"- RAM em uso {r.Memoria.FracaoUso * 100:0}%, reservada {r.Memoria.FracaoReservada * 100:0}%",
            r.Apps.Count > 0 ? "- Maiores: " + string.Join(", ", r.Apps.Select(a => $"{a.Nome} {Formato.Bytes(a.Bytes)}")) : "",
        ]);
    }

    private static string Armazenamento(RetratoDoPc r) =>
        Linhas(r.Unidades.Select(u => $"- {u.Nome} {Formato.Bytes(u.Livre)} livres de {Formato.Bytes(u.Total)}"));

    private static string Inicio(RetratoDoPc r) => Linhas(
    [
        r.NoInicio.Count > 0 ? "- Ligados: " + string.Join(", ", r.NoInicio) : "",
        $"- Desligados: {r.InicioDesligados}",
    ]);

    private static string JogosEDesempenho(RetratoDoPc r) => Linhas(
    [
        r.Jogos.Count > 0 ? "- Instalados: " + string.Join(", ", r.Jogos) : "- Nenhum jogo encontrado nas lojas.",
        .. r.Fps.Select(f => $"- {f.Jogo}: média {f.FpsMedio:0} FPS, 1% baixo {f.Baixo1:0}, {f.Partidas} partida(s)"),
        .. r.Partidas.Select(p => $"- Gravada {p.Inicio:dd/MM HH:mm} {p.Jogo}: {p.FpsMedio:0} FPS (pior 1% {p.FpsPior1:0}{(p.PiorQuadroMs > 0 ? $", {p.Engasgos} engasgo(s), pior quadro {p.PiorQuadroMs:0} ms" : "")}), CPU {p.Cpu:0}%, GPU {p.Gpu:0}%, RAM {p.Ram:0}%. {string.Join("; ", p.Conclusoes)}"),
    ]);

    private static string Rede(RetratoDoPc r) => Linhas(
    [
        .. r.Dns.Select(d => "- DNS de " + d),
        .. r.Testes.Select(x => $"- {x.Quando:dd/MM HH:mm}: {x.Desce:0} Mbps desce, {x.Sobe:0} sobe, ping {x.Ping:0} ms"),
    ]);

    private static string Ajustes(RetratoDoPc r) => Linhas(
    [
        $"- Aplicados: {r.Aplicadas}",
        .. r.NaoAplicadas.GroupBy(o => o.Grupo).Select(g => $"- Opcionais desligados em {g.Key}: {string.Join(", ", g.Select(o => o.Titulo))}"),
    ]);
}

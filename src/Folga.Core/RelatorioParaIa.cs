using System.Text;
using System.Text.Json;

namespace Folga.Core;

public sealed record SecaoDoRelatorio(string Id, string Titulo, string Descricao, Func<string> Ler);

public static class RelatorioParaIa
{
    public const string Orientacao =
        "Você está ajudando a pessoa dona deste computador a deixá-lo melhor, usando os dados abaixo, lidos pelo app Folga. " +
        "Responda em português. Aponte primeiro o que mais pesa, diga o que cada mudança melhora e o que ela custa, " +
        "e não invente medidas que não estão nos dados. Não mude nada no computador sem a pessoa pedir. " +
        "Quando o Folga tiver a opção, diga em qual aba dele ela está: Memória, Limpeza, Espaço, Inicialização, Jogos, " +
        "Sensores, Meu PC, Ferramentas, Rede ou Ajustes.";

    public static readonly SecaoDoRelatorio[] Secoes =
    [
        new("pc", "Peças do computador", "Windows, processador, placa-mãe, memória, placa de vídeo, driver, monitores e discos.", Pc),
        new("uso_agora", "Uso neste momento", "Memória, temperaturas, uso de CPU e GPU e os apps que mais gastam RAM.", Uso),
        new("armazenamento", "Espaço em disco", "Tamanho e espaço livre de cada unidade.", Armazenamento),
        new("inicializacao", "Abre com o Windows", "Programas que abrem junto com o Windows e se estão ligados.", Inicio),
        new("jogos", "Jogos e desempenho", "Jogos instalados, média de FPS e partidas gravadas com o gargalo de cada uma.", JogosEDesempenho),
        new("rede", "Rede", "DNS em uso e os últimos testes de velocidade.", Rede),
        new("otimizacoes", "Ajustes do Windows", "Cada otimização que o Folga oferece e se já está aplicada.", Ajustes),
    ];

    public static string Ler(SecaoDoRelatorio secao)
    {
        string texto;
        try { texto = secao.Ler(); }
        catch (Exception e) { texto = "Não consegui ler: " + e.Message; }
        return Falhas.Limpar($"## {secao.Titulo}\n\n{(texto.Trim().Length == 0 ? "Sem dados." : texto.Trim())}\n");
    }

    public static string Completo() =>
        $"# Diagnóstico do PC (Folga)\n\n{Orientacao}\n\nGerado em {DateTime.Now:dd/MM/yyyy HH:mm}.\n\n" +
        string.Join("\n", Secoes.Select(Ler));

    private static string Gb(long bytes) => Formato.Bytes(bytes);

    private static string Pc()
    {
        var t = new StringBuilder();
        var m = Maquina.Ler();
        t.AppendLine($"- Windows: {MeuPc.Windows()}");
        t.AppendLine($"- Processador: {MeuPc.Processador()} ({Environment.ProcessorCount} threads)");
        t.AppendLine($"- Placa-mãe: {MeuPc.PlacaMae()}");
        t.AppendLine($"- Memória: {Gb(m.RamBytes)}");
        foreach (var p in MeuPc.Pentes()) t.AppendLine($"  - {p.Posicao}: {Gb(p.Bytes)} a {p.Mhz} MHz {p.Fabricante} {p.Modelo}");
        var driver = Driver.Ler(m.Gpu);
        t.AppendLine($"- Placa de vídeo: {m.Gpu} ({Gb(m.VramBytes)}), driver {driver?.Versao ?? "desconhecido"}{(driver?.Data is { } d ? $" de {d:dd/MM/yyyy}" : "")}");
        foreach (var tela in MeuPc.Monitores())
            t.AppendLine($"- Monitor: {tela.Nome}, {tela.Largura}x{tela.Altura} a {tela.Hertz} Hz (aceita {tela.HertzMaximo} Hz){(tela.Principal ? ", principal" : "")}");
        foreach (var disco in MeuPc.Discos()) t.AppendLine($"- Disco: {disco.Nome}, {disco.Tipo}, {Gb(disco.Bytes)}");
        return t.ToString();
    }

    private static string Uso()
    {
        var t = new StringBuilder();
        var m = Memoria.Ler();
        t.AppendLine($"- Memória em uso: {Gb(m.EmUso)} de {Gb(m.Total)} ({m.FracaoUso:P0}); reservada: {m.FracaoReservada:P0}");

        var r = DoAppAberto() ?? DiretoDosSensores();
        string V(float? v, string unidade) => v is { } x ? $"{x:0}{unidade}" : "sem leitura";
        t.AppendLine($"- CPU: uso {V(r.CpuUso, "%")}, temperatura {V(r.CpuTemp, " °C")}, consumo {V(r.CpuWatts, " W")}, clock {V(r.CpuMhz, " MHz")}");
        t.AppendLine($"- GPU: uso {V(r.GpuUso, "%")}, temperatura {V(r.GpuTemp, " °C")}, consumo {V(r.GpuWatts, " W")}, clock {V(r.GpuMhz, " MHz")}");
        t.AppendLine($"- VRAM em uso: {V(r.VramUsadaMb, " MB")} de {V(r.VramTotalMb, " MB")}; temperatura do disco: {V(r.DiscoTemp, " °C")}");
        if (r.CpuTemp == null) t.AppendLine("- A temperatura do processador só aparece com o Folga aberto como administrador e o driver PawnIO.");

        t.AppendLine("\nApps que mais usam RAM agora:");
        foreach (var a in Agrupador.Agrupar().Apps.Take(12)) t.AppendLine($"- {a.Nome}: {Gb(a.Privada)}");
        return t.ToString();
    }

    private static Resumo? DoAppAberto()
    {
        try
        {
            string arquivo = Path.Combine(Config.Pasta, "api.json");
            if (!File.Exists(arquivo)) return null;
            using var api = JsonDocument.Parse(File.ReadAllText(arquivo));
            using var cliente = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
            using var pedido = new HttpRequestMessage(HttpMethod.Get, $"http://127.0.0.1:{api.RootElement.GetProperty("porta").GetInt32()}/status");
            pedido.Headers.Add("X-Folga", api.RootElement.GetProperty("senha").GetString());
            using var resposta = cliente.Send(pedido);
            if (!resposta.IsSuccessStatusCode) return null;
            using var corpo = JsonDocument.Parse(resposta.Content.ReadAsStream());
            return corpo.RootElement.GetProperty("sensores").Deserialize<Resumo>();
        }
        catch (Exception e) when (e is IOException or HttpRequestException or TaskCanceledException or JsonException or KeyNotFoundException or UnauthorizedAccessException or InvalidOperationException)
        {
            return null;
        }
    }

    private static Resumo DiretoDosSensores()
    {
        using var sensores = new Sensores();
        sensores.Ler();
        Thread.Sleep(600);
        return sensores.Ler().Resumo;
    }

    private static string Armazenamento() =>
        string.Join("\n", DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed && d.IsReady)
            .Select(d => $"- {d.Name} {Gb(d.TotalFreeSpace)} livres de {Gb(d.TotalSize)}"));

    private static string Inicio()
    {
        var itens = Inicializacao.Listar();
        return string.Join("\n", itens.OrderByDescending(i => i.Ativo).Select(i => $"- {i.Nome}: {(i.Ativo ? "ligado" : "desligado")}"));
    }

    private static string JogosEDesempenho()
    {
        var t = new StringBuilder();
        var jogos = Jogos.Listar();
        t.AppendLine(jogos.Count == 0 ? "Nenhum jogo encontrado nas lojas." : "Jogos instalados: " + string.Join(", ", jogos.Select(j => $"{j.Nome} ({j.Loja})")));

        var sessoes = HistoricoDeFps.Ler();
        if (sessoes.Count > 0) t.AppendLine("\nMédia de FPS por jogo:");
        foreach (var nome in sessoes.Select(s => s.Jogo).Distinct())
            if (HistoricoDeFps.Resumir(sessoes, nome) is { } f)
                t.AppendLine($"- {f.Jogo}: {f.FpsMedio:0} FPS (1% mais baixo: {f.Baixo1:0}), {f.Partidas} partidas, {f.Segundos / 60} min");

        var partidas = new Partidas().Ler().Take(10).ToList();
        if (partidas.Count > 0) t.AppendLine("\nPartidas gravadas (as mais recentes):");
        foreach (var p in partidas)
            t.AppendLine($"- {p.Inicio:dd/MM HH:mm} {p.Jogo}: {p.FpsMedio:0} FPS (pior 1%: {p.FpsPior1:0}), CPU {p.Cpu:0}%, GPU {p.Gpu:0}%, RAM {p.Ram:0}%, " +
                         $"CPU {p.CpuTemp:0} °C, GPU {p.GpuTemp:0} °C. {string.Join("; ", p.Conclusoes)}.");
        return t.ToString();
    }

    private static string Rede()
    {
        var t = new StringBuilder();
        foreach (var a in new TrocaDeDns().Adaptadores())
            t.AppendLine($"- {a.Nome}: DNS {ProvedoresDeDns.Nomear(a.Atuais)}{(a.Fixos.Length == 0 ? " (automático)" : "")}");
        var testes = new HistoricoDeRede().Ler().TakeLast(10).Reverse().ToList();
        if (testes.Count == 0) t.AppendLine("- Nenhum teste de velocidade guardado.");
        foreach (var r in testes) t.AppendLine($"- {r.Quando:dd/MM HH:mm}: download {r.Desce:0} Mbps, upload {r.Sobe:0} Mbps, ping {r.Ping:0} ms");
        return t.ToString();
    }

    private static string Ajustes()
    {
        var otimizador = new Otimizador();
        return string.Join("\n", Otimizador.Todas.Select(o =>
            $"- [{(otimizador.Ligada(o) ? "aplicado" : "não aplicado")}] {o.Grupo}: {o.Titulo}. {o.Descricao}"));
    }
}

using System.Text.RegularExpressions;

namespace Folga.Core;

public enum Gravidade { Alta, Media, Baixa }

public enum Assunto { Jogos, Espaco, Internet, Sistema }

/// <param name="Aba">aba do app que resolve, pelo nome (vazio quando se resolve fora do Folga)</param>
public sealed record Problema(Gravidade Gravidade, Assunto Assunto, string Titulo, string Evidencia, string Solucao, string Cuidado = "", string Aba = "");

public static class AnaliseDoPc
{
    private const long Gb = 1024L * 1024 * 1024;

    public static List<Problema> Problemas(RetratoDoPc r)
    {
        var p = new List<Problema>();
        var sistema = Environment.GetFolderPath(Environment.SpecialFolder.Windows).Split('\\')[0];

        foreach (var u in r.Unidades.Where(u => u.Total > 0))
        {
            double livre = (double)u.Livre / u.Total;
            if (livre >= 0.15 && u.Livre >= 30 * Gb) continue;
            bool grave = livre < 0.10 || u.Livre < 15 * Gb;
            bool doWindows = u.Nome.Equals(sistema, StringComparison.OrdinalIgnoreCase);
            p.Add(new(grave ? Gravidade.Alta : Gravidade.Media, Assunto.Espaco, $"Unidade {u.Nome} com pouco espaço",
                $"{Formato.Bytes(u.Livre)} livres de {Formato.Bytes(u.Total)} ({livre * 100:0}%)",
                doWindows ? "Aba Limpeza: analisar e apagar o que vier marcado. Depois, aba Espaço para achar as pastas grandes."
                          : "Aba Espaço: medir a unidade e mover ou apagar o que for grande.",
                doWindows ? "O que a Limpeza apaga não vai para a Lixeira." : "Confira antes de apagar arquivos pessoais.",
                doWindows ? "Limpeza" : "Espaco"));
        }

        double reservada = r.Memoria.FracaoReservada, emUso = r.Memoria.FracaoUso;
        if (reservada >= 0.85 || emUso >= 0.85)
            p.Add(new(reservada >= 0.90 || emUso >= 0.92 ? Gravidade.Alta : Gravidade.Media, Assunto.Jogos, "Memória quase no limite",
                $"em uso {emUso * 100:0}%, reservada {reservada * 100:0}%; maiores: " +
                string.Join(", ", r.Apps.Take(3).Select(a => $"{a.Nome} {Formato.Bytes(a.Bytes)}")),
                "Aba Memória: marcar no grupo o que pode fechar antes de jogar e usar Ctrl+Alt+F10 ou o Modo jogo.",
                "Não desligue o arquivo de paginação.", "Memoria"));

        foreach (var t in r.Telas.Where(t => t.HertzMaximo - t.Hertz >= 5))
            p.Add(new(Gravidade.Alta, Assunto.Jogos, $"Monitor {t.Nome} abaixo do máximo",
                $"está em {t.Hertz} Hz e aceita {t.HertzMaximo} Hz",
                "Windows: Configurações > Sistema > Tela > Tela avançada > escolher a maior taxa."));

        if (r.Pentes.Count == 1)
            p.Add(new(Gravidade.Media, Assunto.Jogos, "Um pente de memória só", $"1 pente de {Formato.Bytes(r.Pentes[0].Bytes)}",
                "Instalar um segundo pente igual para a memória funcionar em dois canais.",
                "É compra de peça: confira o manual da placa-mãe antes."));
        // A velocidade que o firmware anuncia nem sempre é a do kit: quando ela não passa da configurada, nada se conclui.
        const string cuidadoBios = "Mexer na BIOS: se o PC não iniciar, restaure os padrões.";
        // Em notebook o limite é de fábrica e quase nunca há XMP.
        var pentes = r.Notebook ? [] : r.Pentes;
        if (pentes.FirstOrDefault(x => x.MhzMaximo - x.Mhz >= 100) is { } lento)
            p.Add(new(Gravidade.Media, Assunto.Jogos, "Memória abaixo da velocidade do pente",
                $"configurada a {lento.Mhz} MT/s; o pente anuncia {lento.MhzMaximo} MT/s",
                "Ligar o perfil XMP/EXPO na BIOS. Se não houver a opção, o limite é da placa ou do processador.", cuidadoBios));
        else if (pentes.Count > 0 && pentes.All(x => x.Mhz is 2133 or 2400 or 2666 or 4800))
            p.Add(new(Gravidade.Media, Assunto.Jogos, "Memória possivelmente sem o perfil de fábrica",
                $"pentes a {r.Pentes[0].Mhz} MHz, a velocidade básica",
                "Conferir na etiqueta ou no site do fabricante; se for maior, ligar XMP/EXPO na BIOS.", cuidadoBios));

        p.AddRange(Placa(r));

        if (r.Sensores.CpuTemp >= 85)
            p.Add(new(Gravidade.Alta, Assunto.Jogos, "Processador quente agora", $"{r.Sensores.CpuTemp:0} °C com {r.Sensores.CpuUso:0}% de uso",
                "Limpar o cooler, conferir pasta térmica e a ventilação. Aba Sensores para acompanhar.", "", "Sensores"));
        if (r.Sensores.GpuTemp >= 84)
            p.Add(new(Gravidade.Alta, Assunto.Jogos, "Placa de vídeo quente agora", $"{r.Sensores.GpuTemp:0} °C com {r.Sensores.GpuUso:0}% de uso",
                "Melhorar o fluxo de ar do gabinete e limpar a placa. Limitar o FPS reduz o calor.", "", "Sensores"));

        foreach (var partida in r.Partidas.GroupBy(x => x.Jogo).Select(g => g.MaxBy(x => x.Inicio)!).Take(3))
            if (partida.Sugestoes.FirstOrDefault(s => !s.Contains("não há o que mudar")) is { } sugestao)
                p.Add(new(Gravidade.Media, Assunto.Jogos, $"{partida.Jogo}: {string.Join("; ", partida.Conclusoes)}",
                    $"partida de {partida.Inicio:dd/MM}: {partida.FpsMedio:0} FPS, pior 1% {partida.FpsPior1:0}",
                    sugestao + " Gravar outra partida (Ctrl+Alt+F8) para comparar.", "", "Sensores"));

        var deJogo = r.NaoAplicadas.Where(o => o.Grupo == "Jogos").ToList();
        if (deJogo.Count > 0)
            p.Add(new(Gravidade.Media, Assunto.Jogos, "Ajustes de jogo desligados", string.Join(", ", deJogo.Select(o => o.Titulo)),
                "Aba Otimizar, grupo Jogos. Cada item volta como era.", "", "Otimizar"));

        if (r.Driver?.Data is { } data && (r.Agora - data).TotalDays > 180)
            p.Add(new(Gravidade.Baixa, Assunto.Jogos, "Driver de vídeo antigo", $"versão {r.Driver.Versao}, de {data:dd/MM/yyyy}",
                "Aba Ferramentas: Verificar o driver e abrir a página oficial.", "", "Ferramentas"));

        if (r.NoInicio.Count >= 8)
            p.Add(new(Gravidade.Baixa, Assunto.Sistema, "Muitos programas abrem com o Windows",
                $"{r.NoInicio.Count} ligados: {string.Join(", ", r.NoInicio.Take(12))}",
                "Aba Inicialização: desligar o que não precisa abrir sozinho. Dá para religar.",
                "Mantenha antivírus, drivers e o anti-cheat dos jogos usados.", "Inicio"));

        if (r.Testes.Count > 0 && r.Testes[0].Ping >= 60)
            p.Add(new(Gravidade.Media, Assunto.Internet, "Ping alto", $"{r.Testes[0].Ping:0} ms no último teste",
                "Testar com cabo no lugar do Wi-Fi, fechar downloads e repetir na aba Rede. Trocar o DNS não muda o ping do jogo.", "", "Rede"));

        return [.. p.OrderBy(x => x.Gravidade)];
    }

    private static readonly Regex Integrada = new(@"Intel.*(U?HD Graphics|Iris)|^AMD Radeon(\(TM\))? Graphics$", RegexOptions.IgnoreCase);
    private static readonly Regex Dedicada = new(@"GeForce|\bRTX\b|\bGTX\b|Radeon (\(TM\) )?RX\b|\bArc\b.*\b[AB]\d{3}", RegexOptions.IgnoreCase);

    /// <summary>Ligação da placa de vídeo e firmware. Em notebook a ligação é de fábrica: nada disso se aplica.</summary>
    private static IEnumerable<Problema> Placa(RetratoDoPc r)
    {
        if (r.Notebook) yield break;
        const string cuidado = "Mexer na BIOS: se o PC não iniciar, restaure os padrões.";

        if (r.Telas.FirstOrDefault(t => t.Principal) is { } tela && Integrada.IsMatch(tela.Placa) && Dedicada.IsMatch(r.Placa))
            yield return new(Gravidade.Alta, Assunto.Jogos, "Monitor ligado na placa-mãe",
                $"a tela principal usa {tela.Placa}, e há uma {r.Placa} no PC",
                "Passar o cabo do monitor para uma saída da placa de vídeo.");

        if (r.Nvidia is { } n)
        {
            // Só a largura: a geração da PCIe cai sozinha com a placa parada.
            if (n.Linhas > 0 && n.Linhas < n.LinhasMaximas)
                yield return new(Gravidade.Media, Assunto.Jogos, $"Placa de vídeo em x{n.Linhas}",
                    $"usando {n.Linhas} de {n.LinhasMaximas} linhas PCIe",
                    "Conferir se a placa está bem encaixada no primeiro slot, e no manual se algum SSD divide linhas com ela.",
                    "Desligue o PC da tomada antes de abrir.");
            // Antes da série 30 a placa não tem o recurso: não há o que ligar.
            if (n.ReBar == false && Regex.IsMatch(r.Placa, @"\bRTX\s*[3-9]0\d0\b"))
                yield return new(Gravidade.Media, Assunto.Jogos, "Resizable BAR desligado",
                    $"o processador enxerga só {n.Bar1Mb} MB da memória da placa por vez",
                    "Ligar Above 4G Decoding e Re-Size BAR na BIOS. Placas-mãe antigas precisam antes de uma BIOS nova.", cuidado);
        }

        if (r.Bios is not { } bios) yield break;
        // Intel de mesa de 13ª e 14ª geração: a correção de tensão saiu nas BIOS a partir do fim de setembro de 2024.
        if (Regex.IsMatch(r.Processador, @"i[3579]-1[34]\d{3}(K|KF|KS|F|T)?\b") && bios < new DateTime(2024, 10, 1))
            yield return new(Gravidade.Alta, Assunto.Sistema, "BIOS anterior à correção da Intel",
                $"BIOS de {bios:dd/MM/yyyy} num processador de 13ª ou 14ª geração",
                "Atualizar a BIOS pelo site do fabricante da placa-mãe: a correção (microcode 0x12B) evita degradação do processador.",
                "Atualização de BIOS não pode ser interrompida.");
        else if ((r.Agora - bios).TotalDays > 3 * 365)
            yield return new(Gravidade.Baixa, Assunto.Sistema, "BIOS antiga", $"de {bios:dd/MM/yyyy}",
                "Ver no site do fabricante da placa-mãe se há versão nova, principalmente para memória e Resizable BAR.",
                "Atualização de BIOS não pode ser interrompida.");
    }

    public static List<string> JaEstaCerto(RetratoDoPc r, Assunto? foco)
    {
        var certo = new List<string>();
        bool Interessa(Assunto a) => foco == null || foco == a;
        if (Interessa(Assunto.Jogos))
        {
            if (r.Telas.Count > 0 && r.Telas.All(t => t.HertzMaximo - t.Hertz < 5)) certo.Add("monitores na taxa máxima");
            if (r.Pentes.Count >= 2) certo.Add($"memória em {r.Pentes.Count} pentes");
            if (r.Nvidia is { ReBar: true }) certo.Add("Resizable BAR ligado");
            if (r.Nvidia is { LinhasMaximas: > 0 } n && n.Linhas == n.LinhasMaximas) certo.Add($"placa de vídeo em x{n.Linhas}");
            if (r.Aplicadas > 0 && r.NaoAplicadas.All(o => o.Grupo != "Jogos")) certo.Add("ajustes de jogo do Windows ligados");
            if (r.Sensores is { CpuTemp: < 85, GpuTemp: < 84 }) certo.Add("temperaturas normais agora");
            if (r.Driver?.Data is { } data && (r.Agora - data).TotalDays <= 180) certo.Add("driver de vídeo recente");
        }
        if (Interessa(Assunto.Internet) && r.Testes.Count > 0 && r.Testes[0].Ping < 60) certo.Add("ping baixo no último teste");
        return certo;
    }

    public static List<string> FaltaSaber(RetratoDoPc r, Assunto? foco)
    {
        var falta = new List<string>();
        bool Interessa(Assunto a) => foco == null || foco == a;
        if (Interessa(Assunto.Jogos))
        {
            if (r.Partidas.Count == 0) falta.Add("Nenhuma partida gravada, então não dá para dizer o que limita os jogos. Para conseguir: abrir o jogo e usar Ctrl+Alt+F8 por alguns minutos.");
            if (r.Sensores.CpuTemp == null) falta.Add("Sem temperatura do processador: o Folga precisa estar aberto como administrador, com o driver PawnIO.");
        }
        if (Interessa(Assunto.Internet) && r.Testes.Count == 0) falta.Add("Nenhum teste de velocidade: aba Rede, Testar agora.");
        falta.AddRange(r.Falhas.Select(f => "Não consegui ler " + f));
        return falta;
    }
}

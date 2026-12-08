using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Folga.Core;

public sealed record AjusteDePlaca(string Id, string Titulo, string Descricao, string[] Palavras, string? NomeParecido = null, bool VelocidadeFixa = false);

public sealed record PropriedadeDaPlaca(string Adaptador, long Velocidade, string Palavra, string Nome, string Valor, string[] Validos);

public sealed record PlacaGuardada(string Adaptador, string Palavra, string Valor);

public enum EstadoDoAjuste { Indisponivel, Aplicado, NaoAplicado }

public sealed class AjustesDaPlaca(string? arquivo = null, Func<string, (int Codigo, string Saida)>? powershell = null)
{
    public static readonly AjusteDePlaca[] Todos =
    [
        new("lso", "Desligar o envio em lote (LSO v2, IPv4 e IPv6)",
            "A placa junta pacotes grandes antes de enviar. Desligado, cada pacote sai na hora; o custo é um pouco mais de uso do processador.",
            ["*LsoV2IPv4", "*LsoV2IPv6"], "Large Send Offload"),
        new("eee", "Desligar a Ethernet com eficiência de energia (EEE)",
            "Coloca a placa para dormir quando há pouco tráfego, e acordar leva um instante. Desligada, a placa fica sempre pronta.",
            ["*EEE", "EEELinkAdvertisement", "EnableEEE"], "Energy.?Efficient|\\bEEE\\b"),
        new("verde", "Desligar a Ethernet Verde (Green Ethernet)",
            "Reduz a potência do sinal quando detecta pouco tráfego. Desligada, a placa mantém o sinal sempre completo.",
            ["EnableGreenEthernet", "GreenEthernet"], "Green Ethernet"),
        new("gigalite", "Desligar o Gigabit Lite",
            "Deixa a placa aceitar uma velocidade menor combinada com o roteador. Desligado, ela só aceita a velocidade normal.",
            ["GigaLite", "*GigaLite"], "Giga ?Lite"),
        new("economia", "Desligar o modo de economia de energia",
            "Modo econômico geral da placa, pensado para escritório e notebook.",
            ["PowerSavingMode", "ULPMode", "ReduceSpeedOnPowerDown"], "Power Saving Mode|Ultra Low Power|Reduce Speed On Power Down"),
        new("velocidade", "Travar a velocidade em 1 Gbps Full Duplex",
            "Desliga a negociação automática e trava a velocidade atual. Só vale se a conexão oscila entre velocidades. Se o cabo ou o roteador não aceitarem, a rede cai: desligue este ajuste.",
            ["*SpeedDuplex"], VelocidadeFixa: true),
    ];

    private const string UmGigabitCompleto = "6";
    private const string Automatico = "0";

    private readonly string _arquivo = arquivo ?? Path.Combine(Config.Pasta, "placa.json");
    private readonly Func<string, (int Codigo, string Saida)> _powershell = powershell ?? NoPowerShell;

    public bool PodeDesfazer => File.Exists(_arquivo);

    public List<PropriedadeDaPlaca> Ler()
    {
        const string script =
            "$ErrorActionPreference = 'Stop'\n$ProgressPreference = 'SilentlyContinue'\n" +
            "[Console]::OutputEncoding = [System.Text.Encoding]::UTF8\n" +
            "$saida = foreach ($p in (Get-NetAdapter -Physical | Where-Object { $_.Status -eq 'Up' -and $_.MediaType -eq '802.3' })) {\n" +
            "  Get-NetAdapterAdvancedProperty -Name $p.Name -AllProperties -ErrorAction SilentlyContinue | ForEach-Object {\n" +
            "    [pscustomobject]@{ Adaptador = $p.Name; Velocidade = [int64]$p.Speed; Palavra = $_.RegistryKeyword; Nome = $_.DisplayName;\n" +
            "      Valor = ($_.RegistryValue -join ','); Validos = @($_.ValidRegistryValues) } } }\n" +
            "ConvertTo-Json -InputObject @($saida) -Compress -Depth 4";
        var (codigo, saida) = _powershell(script);
        return codigo == 0 ? Interpretar(saida) : [];
    }

    public static List<PropriedadeDaPlaca> Interpretar(string json)
    {
        try
        {
            int inicio = json.IndexOf('[');
            if (inicio < 0) return [];
            using var documento = JsonDocument.Parse(json[inicio..]);
            var lista = new List<PropriedadeDaPlaca>();
            foreach (var item in documento.RootElement.EnumerateArray())
            {
                string Texto(string nome) => item.TryGetProperty(nome, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : "";
                long velocidade = item.TryGetProperty("Velocidade", out var s) && s.TryGetInt64(out long b) ? b : 0;
                string[] validos = item.TryGetProperty("Validos", out var v2)
                    ? v2.ValueKind == JsonValueKind.Array ? [.. v2.EnumerateArray().Select(x => x.ToString())] : [v2.ToString()]
                    : [];
                if (Texto("Adaptador").Length > 0 && Texto("Palavra").Length > 0)
                    lista.Add(new(Texto("Adaptador"), velocidade, Texto("Palavra"), Texto("Nome"), Texto("Valor"), validos));
            }
            return lista;
        }
        catch (JsonException) { return []; }
    }

    public static IEnumerable<PropriedadeDaPlaca> Daqui(AjusteDePlaca ajuste, IEnumerable<PropriedadeDaPlaca> todas) =>
        todas.Where(p => p.Validos.Contains(Automatico) && (
            ajuste.Palavras.Contains(p.Palavra, StringComparer.OrdinalIgnoreCase) ||
            (ajuste.NomeParecido != null && Regex.IsMatch(p.Nome, ajuste.NomeParecido, RegexOptions.IgnoreCase))));

    private static string? Alvo(AjusteDePlaca ajuste, PropriedadeDaPlaca p) =>
        !ajuste.VelocidadeFixa ? Automatico
        : p.Velocidade == 1_000_000_000 && p.Validos.Contains(UmGigabitCompleto) ? UmGigabitCompleto
        : null;

    public EstadoDoAjuste Estado(AjusteDePlaca ajuste, IEnumerable<PropriedadeDaPlaca> todas)
    {
        var alvos = Daqui(ajuste, todas).Where(p => Alvo(ajuste, p) != null).ToList();
        if (alvos.Count == 0) return EstadoDoAjuste.Indisponivel;
        return alvos.All(p => p.Valor == Alvo(ajuste, p)) ? EstadoDoAjuste.Aplicado : EstadoDoAjuste.NaoAplicado;
    }

    public bool Aplicar(AjusteDePlaca ajuste)
    {
        var alvos = Daqui(ajuste, Ler()).Where(p => Alvo(ajuste, p) != null && p.Valor != Alvo(ajuste, p)).ToList();
        if (alvos.Count == 0) return false;

        var guardadas = Guardadas();
        guardadas.AddRange(alvos.Where(p => guardadas.All(g => g.Adaptador != p.Adaptador || g.Palavra != p.Palavra))
            .Select(p => new PlacaGuardada(p.Adaptador, p.Palavra, p.Valor)));
        Directory.CreateDirectory(Path.GetDirectoryName(_arquivo)!);
        if (!Config.PodeGravar(_arquivo)) return false;
        File.WriteAllText(_arquivo, JsonSerializer.Serialize(guardadas));

        return Rodar(alvos.Select(p => (p.Adaptador, p.Palavra, Alvo(ajuste, p)!)));
    }

    public bool Desfazer(AjusteDePlaca ajuste)
    {
        var atuais = Daqui(ajuste, Ler()).ToList();
        var guardadas = Guardadas();
        var voltar = new List<(string Adaptador, string Palavra, string Valor)>();
        foreach (var p in atuais)
        {
            string? antes = guardadas.FirstOrDefault(g => g.Adaptador == p.Adaptador && g.Palavra == p.Palavra)?.Valor;
            if (antes != null && antes != p.Valor && Valido(antes)) voltar.Add((p.Adaptador, p.Palavra, antes));
        }
        if (voltar.Count == 0) return false;
        if (!Rodar(voltar)) return false;

        guardadas.RemoveAll(g => voltar.Any(v => v.Adaptador == g.Adaptador && v.Palavra == g.Palavra));
        if (guardadas.Count == 0) File.Delete(_arquivo);
        else File.WriteAllText(_arquivo, JsonSerializer.Serialize(guardadas));
        return true;
    }

    private static bool Valido(string valor) => Regex.IsMatch(valor, @"^\d{1,4}$");

    private static string Aspas(string texto) => "'" + texto.Replace("'", "''") + "'";

    public static string Comandos(IEnumerable<(string Adaptador, string Palavra, string Valor)> mudancas)
    {
        var lista = mudancas.ToList();
        var texto = new StringBuilder("$ErrorActionPreference = 'Stop'\n$ProgressPreference = 'SilentlyContinue'\n");
        foreach (var (adaptador, palavra, valor) in lista)
        {
            if (!Valido(valor) || !Regex.IsMatch(palavra, @"^[\w*.\-]+$")) throw new ArgumentException("Ajuste inválido: " + palavra);
            texto.Append($"Set-NetAdapterAdvancedProperty -Name {Aspas(adaptador)} -RegistryKeyword {Aspas(palavra)} -RegistryValue {Aspas(valor)} -NoRestart\n");
        }
        foreach (var adaptador in lista.Select(m => m.Adaptador).Distinct())
            texto.Append($"Restart-NetAdapter -Name {Aspas(adaptador)} -Confirm:$false\n");
        return texto.ToString();
    }

    private bool Rodar(IEnumerable<(string Adaptador, string Palavra, string Valor)> mudancas) => _powershell(Comandos(mudancas)).Codigo == 0;

    private List<PlacaGuardada> Guardadas()
    {
        try
        {
            return File.Exists(_arquivo)
                ? (JsonSerializer.Deserialize<List<PlacaGuardada>>(File.ReadAllText(_arquivo)) ?? [])
                    .Where(g => g is { Adaptador: not null, Palavra: not null, Valor: not null }).ToList()
                : [];
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { return []; }
    }

    private static (int Codigo, string Saida) NoPowerShell(string script)
    {
        string powershell = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe");
        var inicio = new ProcessStartInfo(powershell, "-NoProfile -NonInteractive -EncodedCommand " + Convert.ToBase64String(Encoding.Unicode.GetBytes(script)))
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardInput = true,
            StandardOutputEncoding = Encoding.UTF8,
        };
        using var processo = Process.Start(inicio)!;
        processo.StandardInput.Close();
        var leitura = processo.StandardOutput.ReadToEndAsync();
        if (!processo.WaitForExit(TimeSpan.FromMinutes(2)))
        {
            processo.Kill(entireProcessTree: true);
            return (-1, "");
        }
        return (processo.ExitCode, leitura.GetAwaiter().GetResult());
    }
}

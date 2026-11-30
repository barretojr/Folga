using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using Microsoft.Win32;

namespace Folga.Core;

public sealed record ProvedorDns(string Nome, string Descricao, string[] Ipv4, string[] Ipv6)
{
    public IEnumerable<string> Enderecos => Ipv4.Concat(Ipv6);
}

public sealed record AdaptadorDns(string Id, string Nome, int Indice, string[] Atuais, string[] Fixos);

public sealed record DnsGuardado(string Id, string[] Fixos);

public static class ProvedoresDeDns
{
    public static readonly ProvedorDns[] Todos =
    [
        new("Google", "Estável e muito usado. Não bloqueia nada.",
            ["8.8.8.8", "8.8.4.4"], ["2001:4860:4860::8888", "2001:4860:4860::8844"]),
        new("Cloudflare", "Feito para responder rápido. Não bloqueia nada.",
            ["1.1.1.1", "1.0.0.1"], ["2606:4700:4700::1111", "2606:4700:4700::1001"]),
        new("Quad9", "Bloqueia endereços conhecidos de vírus e golpes (phishing).",
            ["9.9.9.9", "149.112.112.112"], ["2620:fe::fe", "2620:fe::9"]),
        new("AdGuard · sem anúncios", "Bloqueia anúncios e rastreadores.",
            ["94.140.14.14", "94.140.15.15"], ["2a10:50c0::ad1:ff", "2a10:50c0::ad2:ff"]),
        new("AdGuard · família", "Bloqueia anúncios, rastreadores e conteúdo adulto.",
            ["94.140.14.15", "94.140.15.16"], ["2a10:50c0::bad1:ff", "2a10:50c0::bad2:ff"]),
        new("AdGuard · sem filtro", "Não bloqueia nada.",
            ["94.140.14.140", "94.140.14.141"], ["2a10:50c0::1:ff", "2a10:50c0::2:ff"]),
        new("Control D · malware", "Bloqueia endereços de vírus.",
            ["76.76.2.1", "76.76.10.1"], ["2606:1a40::1", "2606:1a40:1::1"]),
        new("Control D · anúncios", "Bloqueia anúncios e rastreadores.",
            ["76.76.2.2", "76.76.10.2"], ["2606:1a40::2", "2606:1a40:1::2"]),
        new("Control D · família", "Filtro para uso em família.",
            ["76.76.2.4", "76.76.10.4"], ["2606:1a40::4", "2606:1a40:1::4"]),
    ];

    public static string Nomear(IReadOnlyList<string> atuais) =>
        atuais.Count == 0 ? "não informado"
        : Todos.FirstOrDefault(p => p.Ipv4.Contains(atuais[0]))?.Nome ?? string.Join(", ", atuais.Take(2));
}

public sealed class TrocaDeDns(string? arquivo = null, Func<List<AdaptadorDns>>? adaptadores = null, Func<string, bool>? executar = null)
{
    private readonly string _arquivo = arquivo ?? Path.Combine(Config.Pasta, "dns.json");

    public bool PodeDesfazer => File.Exists(_arquivo);

    public List<AdaptadorDns> Adaptadores() => (adaptadores ?? Ler)();

    public bool Aplicar(ProvedorDns provedor)
    {
        var alvos = Adaptadores();
        if (alvos.Count == 0) return false;

        var guardados = Guardados();
        guardados.AddRange(alvos.Where(a => guardados.All(g => g.Id != a.Id)).Select(a => new DnsGuardado(a.Id, a.Fixos)));
        Directory.CreateDirectory(Path.GetDirectoryName(_arquivo)!);
        if (!Config.PodeGravar(_arquivo)) return false;
        File.WriteAllText(_arquivo, JsonSerializer.Serialize(guardados));

        return Rodar(alvos.Select(a => Definir(a.Indice, provedor.Enderecos)));
    }

    public bool Desfazer()
    {
        var guardados = Guardados();
        var comandos = new List<string>();
        foreach (var a in Adaptadores())
        {
            if (guardados.FirstOrDefault(g => g.Id == a.Id) is not { } antes) continue;
            comandos.Add($"Set-DnsClientServerAddress -InterfaceIndex {a.Indice} -ResetServerAddresses");
            var validos = antes.Fixos.Where(f => IPAddress.TryParse(f, out _)).ToList();
            if (validos.Count > 0) comandos.Add(Definir(a.Indice, validos));
        }
        if (comandos.Count == 0 || !Rodar(comandos)) return false;
        File.Delete(_arquivo);
        return true;
    }

    private static string Definir(int indice, IEnumerable<string> enderecos) =>
        $"Set-DnsClientServerAddress -InterfaceIndex {indice} -ServerAddresses " +
        string.Join(",", enderecos.Select(e => $"'{IPAddress.Parse(e)}'"));

    private bool Rodar(IEnumerable<string> comandos) =>
        (executar ?? NoPowerShell)(string.Join("\n", comandos.Prepend("$ErrorActionPreference = 'Stop'").Append("Clear-DnsClientCache")));

    private List<DnsGuardado> Guardados()
    {
        try
        {
            return File.Exists(_arquivo)
                ? (JsonSerializer.Deserialize<List<DnsGuardado>>(File.ReadAllText(_arquivo)) ?? [])
                    .Where(g => g is { Id: not null, Fixos: not null }).ToList()
                : [];
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { return []; }
    }

    private static bool NoPowerShell(string script)
    {
        string powershell = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe");
        string codificado = Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
        return Comando.Rodar(powershell, "-NoProfile -NonInteractive -EncodedCommand " + codificado).Codigo == 0;
    }

    private static List<AdaptadorDns> Ler() =>
        NetworkInterface.GetAllNetworkInterfaces()
            .Where(n => n.OperationalStatus == OperationalStatus.Up &&
                        n.NetworkInterfaceType is NetworkInterfaceType.Ethernet or NetworkInterfaceType.Wireless80211)
            .Select(n => (Placa: n, Ip: n.GetIPProperties()))
            .Where(x => x.Ip.GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(IPAddress.Any)))
            .Select(x => new AdaptadorDns(
                x.Placa.Id, x.Placa.Name, x.Ip.GetIPv4Properties().Index,
                x.Ip.DnsAddresses.OrderBy(a => a.AddressFamily != AddressFamily.InterNetwork).Select(a => a.ToString()).ToArray(),
                [.. Fixos("Tcpip", x.Placa.Id), .. Fixos("Tcpip6", x.Placa.Id)]))
            .ToList();

    private static string[] Fixos(string protocolo, string id)
    {
        using var chave = Registry.LocalMachine.OpenSubKey($@"SYSTEM\CurrentControlSet\Services\{protocolo}\Parameters\Interfaces\{id}");
        return (chave?.GetValue("NameServer") as string ?? "").Split([',', ' '], StringSplitOptions.RemoveEmptyEntries);
    }

    public static byte[] Pergunta(ushort id, string nome)
    {
        var pacote = new List<byte> { (byte)(id >> 8), (byte)id, 1, 0, 0, 1, 0, 0, 0, 0, 0, 0 };
        foreach (var parte in nome.Split('.'))
        {
            pacote.Add((byte)parte.Length);
            pacote.AddRange(Encoding.ASCII.GetBytes(parte));
        }
        pacote.AddRange([0, 0, 1, 0, 1]);
        return [.. pacote];
    }

    public static async Task<double?> MedirMs(string servidor, int porta = 53)
    {
        var tempos = new List<double>();
        string[] nomes = ["example.com", "microsoft.com", "wikipedia.org", "google.com", "github.com"];
        for (int i = 0; i < nomes.Length; i++)
        {
            try
            {
                using var udp = new UdpClient();
                udp.Connect(servidor, porta);
                using var limite = new CancellationTokenSource(TimeSpan.FromMilliseconds(1200));
                ushort id = (ushort)Random.Shared.Next(1, ushort.MaxValue);
                var relogio = Stopwatch.StartNew();
                await udp.SendAsync(Pergunta(id, nomes[i]), limite.Token);
                var resposta = (await udp.ReceiveAsync(limite.Token)).Buffer;
                if (resposta.Length >= 12 && (resposta[0] << 8 | resposta[1]) == id && (resposta[3] & 0x0F) == 0)
                    tempos.Add(relogio.Elapsed.TotalMilliseconds);
            }
            catch (Exception e) when (e is SocketException or OperationCanceledException) { }
        }
        return tempos.Count < 3 ? null : tempos.Order().ElementAt(tempos.Count / 2);
    }
}

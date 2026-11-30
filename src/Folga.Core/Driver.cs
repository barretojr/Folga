// Consulta de versão adaptada de DriverManager.cs do ResetExplode (MIT, © Gustavo).
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Microsoft.Win32;

namespace Folga.Core;

/// <param name="Versao">a que o fabricante usa (NVIDIA 560.94, AMD 24.12.1) ou a do Windows</param>
public sealed record DriverInstalado(string Placa, string Fabricante, string Versao, DateTime? Data);

/// <param name="Nova">null quando não deu para comparar</param>
public sealed record SituacaoDoDriver(string? UltimaVersao, bool? Nova, string Pagina, string Mensagem);

/// <summary>
/// O driver de vídeo instalado e, quando o fabricante permite, o mais novo. O Folga não baixa nem instala driver:
/// abre a página oficial no navegador.
/// </summary>
public static class Driver
{
    private const string Adaptadores = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}";

    public static DriverInstalado? Ler(string placa)
    {
        using var classe = Registry.LocalMachine.OpenSubKey(Adaptadores);
        foreach (var sub in classe?.GetSubKeyNames().Where(n => n.Length == 4 && n.All(char.IsDigit)) ?? [])
        {
            try
            {
                using var k = classe!.OpenSubKey(sub);
                if (k?.GetValue("DriverDesc") as string != placa) continue;
                string windows = k.GetValue("DriverVersion") as string ?? "";
                DateTime? data = DateTime.TryParseExact(k.GetValue("DriverDate") as string, "M-d-yyyy",
                    System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var d) ? d : null;
                string fabricante = Fabricante((k.GetValue("ProviderName") as string) + " " + placa);
                string versao = fabricante switch
                {
                    "NVIDIA" => VersaoDaNvidia(windows),
                    "AMD" => k.GetValue("RadeonSoftwareVersion") as string ?? windows,
                    _ => windows,
                };
                return new DriverInstalado(placa, fabricante, versao, data);
            }
            catch (System.Security.SecurityException) { }
        }
        return null;
    }

    public static string Fabricante(string texto) =>
        texto.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase) ? "NVIDIA"
        : Regex.IsMatch(texto, "AMD|Radeon|Advanced Micro", RegexOptions.IgnoreCase) ? "AMD"
        : texto.Contains("Intel", StringComparison.OrdinalIgnoreCase) ? "Intel" : "";

    /// <summary>O Windows chama de 32.0.15.6094 o que a NVIDIA chama de 560.94.</summary>
    public static string VersaoDaNvidia(string windows)
    {
        string digitos = windows.Replace(".", "");
        if (digitos.Length < 5) return windows;
        digitos = digitos[^5..];
        return $"{digitos[..3]}.{digitos[3..]}";
    }

    public static string PaginaOficial(string fabricante) => fabricante switch
    {
        "NVIDIA" => "https://www.nvidia.com/Download/index.aspx",
        "AMD" => "https://www.amd.com/en/support/download/drivers.html",
        _ => "https://www.intel.com/content/www/us/en/download-center/home.html",
    };

    public static bool MaisNova(string ultima, string instalada) =>
        Version.TryParse(ultima, out var a) && Version.TryParse(instalada, out var b) && a > b;

    public static async Task<SituacaoDoDriver> Verificar(DriverInstalado d, HttpClient cliente, CancellationToken ct = default)
    {
        string pagina = PaginaOficial(d.Fabricante);
        try
        {
            if (d.Fabricante == "NVIDIA") return await Nvidia(d, cliente, ct);
            if (d.Fabricante == "AMD") return await Amd(d, cliente, ct);
            return new SituacaoDoDriver(null, null, pagina, "Para esta placa, confira na página do fabricante.");
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException
                                      or System.Xml.XmlException or InvalidOperationException or FormatException)
        {
            return new SituacaoDoDriver(null, null, pagina, "Não consegui consultar o fabricante. Confira na página oficial.");
        }
    }

    private static SituacaoDoDriver Comparado(DriverInstalado d, string ultima, string pagina) =>
        MaisNova(ultima, d.Versao)
            ? new SituacaoDoDriver(ultima, true, pagina, $"Há um driver mais novo: {ultima} (o seu é {d.Versao}).")
            : new SituacaoDoDriver(ultima, false, pagina, $"Seu driver {d.Versao} está em dia.");

    private static async Task<SituacaoDoDriver> Nvidia(DriverInstalado d, HttpClient cliente, CancellationToken ct)
    {
        var modelo = Regex.Match(d.Placa, @"(RTX|GTX|GT)\s*(\d{3,4})", RegexOptions.IgnoreCase);
        if (!modelo.Success) throw new InvalidOperationException("modelo");
        int n = int.Parse(modelo.Groups[2].Value);
        string serie = modelo.Groups[1].Value.Equals("RTX", StringComparison.OrdinalIgnoreCase) ? $"RTX {n / 100} Series"
                     : n is >= 1600 and < 1700 ? "16 Series" : n is >= 1000 and < 1100 ? "10 Series" : $"{n / 100 * 100} Series";
        bool notebook = Regex.IsMatch(d.Placa, "Laptop|Max-Q|Mobile|Notebook", RegexOptions.IgnoreCase);

        async Task<List<(string Nome, string Valor)>> Lista(int tipo, string pai) =>
            XDocument.Parse(await cliente.GetStringAsync($"https://www.nvidia.com/Download/API/lookupValueSearch.aspx?TypeID={tipo}&ParentID={pai}", ct))
                     .Descendants("LookupValue").Select(x => ((string?)x.Element("Name") ?? "", (string?)x.Element("Value") ?? "")).ToList();

        var familia = (await Lista(2, "1"))
            .Where(s => s.Nome.Contains(serie, StringComparison.OrdinalIgnoreCase) &&
                        s.Nome.Contains("Notebook", StringComparison.OrdinalIgnoreCase) == notebook)
            .OrderBy(s => s.Nome.Length).First();
        var produtos = await Lista(3, familia.Valor);
        var produto = produtos.FirstOrDefault(p => p.Nome.Contains(modelo.Value, StringComparison.OrdinalIgnoreCase));
        if (produto.Valor == null) produto = produtos.First(); // o driver é o mesmo para a série toda

        string json = await cliente.GetStringAsync(
            "https://gfwsl.geforce.com/services_toolkit/services/com/nvidia/services/AjaxDriverService.php?func=DriverManualLookup" +
            $"&psid={int.Parse(familia.Valor)}&pfid={int.Parse(produto.Valor)}&osID=57&languageCode=1033&beta=0&isWHQL=1&dch=1&upCRD=0&qnf=0&sort1=1&numberOfResults=1", ct);
        using var doc = JsonDocument.Parse(json);
        var info = doc.RootElement.GetProperty("IDS")[0].GetProperty("downloadInfo");
        string ultima = info.GetProperty("Version").GetString()!.Trim();
        string link = (info.GetProperty("DownloadURL").GetString() ?? "").Replace("http://", "https://");
        bool oficial = Uri.TryCreate(link, UriKind.Absolute, out var u) && u.Scheme == "https" && u.Host.EndsWith(".nvidia.com", StringComparison.Ordinal);
        return Comparado(d, ultima, oficial ? link : PaginaOficial("NVIDIA"));
    }

    /// <summary>A AMD não tem serviço de versão: lê o número no link do instalador da página do modelo.</summary>
    private static async Task<SituacaoDoDriver> Amd(DriverInstalado d, HttpClient cliente, CancellationToken ct)
    {
        string? pagina = PaginaDaAmd(d.Placa);
        if (pagina == null) return new SituacaoDoDriver(null, null, PaginaOficial("AMD"), "Modelo sem consulta automática. Confira na página da AMD.");
        using var pedido = new HttpRequestMessage(HttpMethod.Get, pagina);
        pedido.Headers.Referrer = new Uri("https://www.amd.com/");
        using var resposta = await cliente.SendAsync(pedido, ct);
        return VersaoNaPaginaDaAmd(await resposta.Content.ReadAsStringAsync(ct)) is { } ultima
            ? Comparado(d, ultima, pagina)
            : new SituacaoDoDriver(null, null, pagina, "A AMD não informou a versão. Confira na página do seu modelo.");
    }

    public static string? PaginaDaAmd(string placa)
    {
        var m = Regex.Match(placa, @"RX\s*(\d{4})\s*(XTX|XT|GRE|M)?\b", RegexOptions.IgnoreCase);
        if (!m.Success) return null;
        int n = int.Parse(m.Groups[1].Value);
        string sufixo = m.Groups[2].Success ? "-" + m.Groups[2].Value.ToLowerInvariant() : "";
        return $"https://www.amd.com/en/support/downloads/drivers.html/graphics/radeon-rx/radeon-rx-{n / 1000}000-series/amd-radeon-rx-{n}{sufixo}.html";
    }

    public static string? VersaoNaPaginaDaAmd(string html)
    {
        var versoes = Regex.Matches(html, @"https://drivers\.amd\.com/drivers/[^""'\s<>\\]*?(\d{2}\.\d{1,2}\.\d{1,2})[^""'\s<>\\]*\.exe",
                                    RegexOptions.IgnoreCase)
                           .Select(x => Version.Parse(x.Groups[1].Value)).ToList();
        return versoes.Count == 0 ? null : versoes.Max()!.ToString();
    }
}

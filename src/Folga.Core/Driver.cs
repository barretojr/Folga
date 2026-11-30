// Versão do driver de vídeo: a instalada vem do registro do Windows; a mais nova, do site do fabricante.
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Microsoft.Win32;

namespace Folga.Core;

/// <param name="Versao">a que o fabricante usa (NVIDIA 560.94, AMD 24.12.1) ou a do Windows</param>
public sealed record DriverInstalado(string Placa, string Fabricante, string Versao, DateTime? Data);

/// <param name="Nova">null quando não deu para comparar</param>
public sealed record SituacaoDoDriver(string? UltimaVersao, bool? Nova, string Pagina, string Mensagem);

/// <summary>O Folga não baixa nem instala driver: informa e abre a página oficial.</summary>
public static class Driver
{
    private const string ClasseDeVideo = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}";
    private const string ListasDaNvidia = "https://www.nvidia.com/Download/API/lookupValueSearch.aspx";
    private const string BuscaDaNvidia = "https://gfwsl.geforce.com/services_toolkit/services/com/nvidia/services/AjaxDriverService.php";

    private static readonly Dictionary<string, string> Paginas = new()
    {
        ["NVIDIA"] = "https://www.nvidia.com/Download/index.aspx",
        ["AMD"] = "https://www.amd.com/en/support/download/drivers.html",
        ["Intel"] = "https://www.intel.com/content/www/us/en/download-center/home.html",
    };

    // ----- instalado -----

    public static DriverInstalado? Ler(string placa)
    {
        using var classe = Registry.LocalMachine.OpenSubKey(ClasseDeVideo);
        if (classe == null) return null;
        foreach (string numero in classe.GetSubKeyNames())
        {
            if (!int.TryParse(numero, out _)) continue; // "Properties" e afins não abrem sem administrador
            try
            {
                using var adaptador = classe.OpenSubKey(numero);
                if (adaptador?.GetValue("DriverDesc") as string != placa) continue;

                string fabricante = Fabricante($"{adaptador.GetValue("ProviderName")} {placa}");
                string doWindows = adaptador.GetValue("DriverVersion") as string ?? "";
                string versao = fabricante == "NVIDIA" ? VersaoDaNvidia(doWindows)
                              : fabricante == "AMD" && adaptador.GetValue("RadeonSoftwareVersion") is string radeon ? radeon
                              : doWindows;
                bool temData = DateTime.TryParseExact(adaptador.GetValue("DriverDate") as string, "M-d-yyyy",
                                                      CultureInfo.InvariantCulture, DateTimeStyles.None, out var data);
                return new DriverInstalado(placa, fabricante, versao, temData ? data : null);
            }
            catch (System.Security.SecurityException) { }
        }
        return null;
    }

    public static string Fabricante(string texto) =>
        Regex.IsMatch(texto, "nvidia", RegexOptions.IgnoreCase) ? "NVIDIA"
        : Regex.IsMatch(texto, "amd|radeon|advanced micro", RegexOptions.IgnoreCase) ? "AMD"
        : Regex.IsMatch(texto, "intel", RegexOptions.IgnoreCase) ? "Intel" : "";

    /// <summary>Os cinco últimos algarismos da versão do Windows são a versão da NVIDIA: 32.0.15.6094 → 560.94.</summary>
    public static string VersaoDaNvidia(string windows)
    {
        var algarismos = new string(windows.Where(char.IsDigit).ToArray());
        return algarismos.Length < 5 ? windows : algarismos[^5..].Insert(3, ".");
    }

    public static string PaginaOficial(string fabricante) => Paginas.GetValueOrDefault(fabricante, Paginas["Intel"]);

    public static bool MaisNova(string ultima, string instalada) =>
        Version.TryParse(ultima, out var u) && Version.TryParse(instalada, out var i) && u.CompareTo(i) > 0;

    // ----- mais novo -----

    public static async Task<SituacaoDoDriver> Verificar(DriverInstalado d, HttpClient cliente, CancellationToken ct = default)
    {
        string pagina = PaginaOficial(d.Fabricante);
        SituacaoDoDriver SemResposta(string porque, string? onde = null) => new(null, null, onde ?? pagina, porque);
        try
        {
            (string? Versao, string Onde) achado = d.Fabricante switch
            {
                "NVIDIA" => await NaNvidia(d.Placa, cliente, ct),
                "AMD" => await NaAmd(d.Placa, cliente, ct),
                _ => (null, pagina),
            };
            if (achado.Versao == null) return SemResposta("Para esta placa, confira na página do fabricante.", achado.Onde);
            bool nova = MaisNova(achado.Versao, d.Versao);
            return new SituacaoDoDriver(achado.Versao, nova, achado.Onde,
                nova ? $"Há um driver mais novo: {achado.Versao} (o seu é {d.Versao})." : $"Seu driver {d.Versao} está em dia.");
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException or System.Xml.XmlException
                                      or InvalidOperationException or FormatException or KeyNotFoundException or IndexOutOfRangeException)
        {
            return SemResposta("Não consegui consultar o fabricante. Confira na página oficial.");
        }
    }

    // A NVIDIA pede dois números: o da família da placa e o de um produto dela.
    private static async Task<(string?, string)> NaNvidia(string placa, HttpClient cliente, CancellationToken ct)
    {
        var modelo = Regex.Match(placa, @"\b(RTX|GTX|GT)\s*(\d{3,4})", RegexOptions.IgnoreCase);
        if (!modelo.Success) return (null, Paginas["NVIDIA"]);

        bool rtx = modelo.Groups[1].Value.Equals("RTX", StringComparison.OrdinalIgnoreCase);
        int numero = int.Parse(modelo.Groups[2].Value, CultureInfo.InvariantCulture);
        // Nomes das famílias no site: "RTX 30 Series", "16 Series", "10 Series", "900 Series".
        string familia = rtx ? $"RTX {numero / 100} Series" : numero >= 1000 ? $"{numero / 100} Series" : $"{numero / 100 * 100} Series";
        bool notebook = Regex.IsMatch(placa, "laptop|max-q|mobile|notebook", RegexOptions.IgnoreCase);

        async Task<IEnumerable<(string Nome, int Numero)>> Lista(int tipo, int pai)
        {
            var xml = XDocument.Parse(await cliente.GetStringAsync($"{ListasDaNvidia}?TypeID={tipo}&ParentID={pai}", ct));
            return xml.Descendants("LookupValue").Select(x => ((string?)x.Element("Name") ?? "", (int?)x.Element("Value") ?? 0)).ToList();
        }

        var serie = (await Lista(2, 1))
            .Where(s => s.Nome.Contains(familia, StringComparison.OrdinalIgnoreCase))
            .Where(s => s.Nome.Contains("Notebook", StringComparison.OrdinalIgnoreCase) == notebook)
            .MinBy(s => s.Nome.Length);
        if (serie.Numero == 0) return (null, Paginas["NVIDIA"]);

        var produtos = (await Lista(3, serie.Numero)).ToList();
        // O driver é o mesmo para a família toda: se o modelo exato não estiver, qualquer um serve.
        var produto = produtos.FirstOrDefault(p => p.Nome.Contains(modelo.Value, StringComparison.OrdinalIgnoreCase));
        if (produto.Numero == 0) produto = produtos[0];

        const string windows64 = "57";
        string resposta = await cliente.GetStringAsync(
            $"{BuscaDaNvidia}?func=DriverManualLookup&psid={serie.Numero}&pfid={produto.Numero}&osID={windows64}" +
            "&languageCode=1033&beta=0&isWHQL=1&dch=1&upCRD=0&qnf=0&sort1=1&numberOfResults=1", ct);

        using var json = JsonDocument.Parse(resposta);
        var dados = json.RootElement.GetProperty("IDS")[0].GetProperty("downloadInfo");
        string link = (dados.GetProperty("DownloadURL").GetString() ?? "").Replace("http://", "https://");
        bool daNvidia = Uri.TryCreate(link, UriKind.Absolute, out var u) && u.Scheme == Uri.UriSchemeHttps &&
                        u.Host.EndsWith(".nvidia.com", StringComparison.OrdinalIgnoreCase);
        return (dados.GetProperty("Version").GetString()?.Trim(), daNvidia ? link : Paginas["NVIDIA"]);
    }

    // A AMD não tem serviço de versão: o número aparece no nome do instalador, na página do modelo.
    private static async Task<(string?, string)> NaAmd(string placa, HttpClient cliente, CancellationToken ct)
    {
        if (PaginaDaAmd(placa) is not { } pagina) return (null, Paginas["AMD"]);
        using var pedido = new HttpRequestMessage(HttpMethod.Get, pagina) { Headers = { Referrer = new Uri("https://www.amd.com/") } };
        using var resposta = await cliente.SendAsync(pedido, ct);
        return (VersaoNaPaginaDaAmd(await resposta.Content.ReadAsStringAsync(ct)), pagina);
    }

    public static string? PaginaDaAmd(string placa)
    {
        var m = Regex.Match(placa, @"\bRX\s*(?<numero>\d{4})(?:\s*(?<sufixo>XTX|XT|GRE|M))?\b", RegexOptions.IgnoreCase);
        if (!m.Success) return null;
        string numero = m.Groups["numero"].Value;
        string nome = m.Groups["sufixo"].Success ? $"{numero}-{m.Groups["sufixo"].Value.ToLowerInvariant()}" : numero;
        return $"https://www.amd.com/en/support/downloads/drivers.html/graphics/radeon-rx/radeon-rx-{numero[0]}000-series/amd-radeon-rx-{nome}.html";
    }

    public static string? VersaoNaPaginaDaAmd(string html) =>
        Regex.Matches(html, @"https://drivers\.amd\.com/drivers/[\w./-]*?(?<versao>\d{2}\.\d{1,2}\.\d{1,2})[\w./-]*\.exe", RegexOptions.IgnoreCase)
             .Select(m => Version.Parse(m.Groups["versao"].Value))
             .Max()?.ToString();
}

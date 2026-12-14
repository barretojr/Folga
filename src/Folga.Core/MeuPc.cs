using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using Microsoft.Win32;

namespace Folga.Core;

/// <param name="Mhz">velocidade configurada</param>
/// <param name="MhzMaximo">a que o firmware diz que o pente aguenta (0 quando não informa)</param>
public sealed record Pente(string Posicao, string Fabricante, string Modelo, long Bytes, int Mhz, int MhzMaximo = 0);

public sealed record Disco(string Nome, string Tipo, long Bytes);

/// <param name="Placa">a placa de vídeo em que a tela está ligada</param>
public sealed record Tela(string Nome, int Largura, int Altura, int Hertz, int HertzMaximo, bool Principal, string Placa = "");

/// <summary>O que este computador tem. Só lê: registro, firmware (SMBIOS) e o próprio Windows. Não pede administrador.</summary>
public static class MeuPc
{
    private static string Registro(string chave, string nome) =>
        Registry.GetValue(@"HKEY_LOCAL_MACHINE\" + chave, nome, null)?.ToString()?.Trim() ?? "";

    public static string Windows()
    {
        const string chave = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion";
        int build = Environment.OSVersion.Version.Build;
        // O registro ainda chama o Windows 11 de "Windows 10": quem manda é o número da compilação.
        string nome = Registro(chave, "ProductName");
        if (build >= 22000) nome = nome.Replace("Windows 10", "Windows 11");
        string versao = Registro(chave, "DisplayVersion");
        return $"{nome} {versao} (compilação {build})".Replace("  ", " ");
    }

    public static string Processador() => Registro(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString");

    public static string PlacaMae()
    {
        const string chave = @"HARDWARE\DESCRIPTION\System\BIOS";
        string bios = Registro(chave, "BIOSVersion");
        return $"{Registro(chave, "BaseBoardManufacturer")} {Registro(chave, "BaseBoardProduct")}".Trim() +
               (bios.Length > 0 ? $" · BIOS {bios}" : "");
    }

    public static DateTime? DataDaBios() =>
        DateTime.TryParseExact(Registro(@"HARDWARE\DESCRIPTION\System\BIOS", "BIOSReleaseDate"), "MM/dd/yyyy",
            System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var data) ? data : null;

    /// <summary>Tem bateria: notebook (ou PC com nobreak ligado por USB, que o Windows conta igual).</summary>
    public static bool Notebook() => GetSystemPowerStatus(out var energia) && (energia.BatteryFlag & 128) == 0 && energia.BatteryFlag != 255;

    // ----- memória (tabela SMBIOS do firmware, estrutura 17) -----

    public static List<Pente> Pentes()
    {
        const uint rsmb = 0x52534D42;
        uint tamanho = GetSystemFirmwareTable(rsmb, 0, null, 0);
        if (tamanho == 0) return [];
        var dados = new byte[tamanho];
        // Os 8 primeiros bytes são o cabeçalho do Windows, antes da tabela.
        return GetSystemFirmwareTable(rsmb, 0, dados, tamanho) == tamanho && tamanho > 8 ? LerPentes(dados.AsSpan(8)) : [];
    }

    public static List<Pente> LerPentes(ReadOnlySpan<byte> tabela)
    {
        var pentes = new List<Pente>();
        int i = 0;
        while (i + 4 <= tabela.Length)
        {
            int tipo = tabela[i], tamanho = tabela[i + 1];
            if (tamanho < 4 || i + tamanho > tabela.Length || tipo == 127) break;
            var parte = tabela.Slice(i, tamanho);

            // Depois da parte fixa vêm os textos, separados por zero e terminados por dois zeros.
            var textos = new List<string>();
            int p = i + tamanho;
            while (p < tabela.Length && tabela[p] != 0)
            {
                int fim = p;
                while (fim < tabela.Length && tabela[fim] != 0) fim++;
                textos.Add(Encoding.ASCII.GetString(tabela[p..fim]).Trim());
                p = fim + 1;
            }
            i = textos.Count == 0 ? i + tamanho + 2 : p + 1;
            if (tipo != 17 || tamanho < 0x15) continue;

            string Texto(ReadOnlySpan<byte> s, int onde) =>
                onde < s.Length && s[onde] > 0 && s[onde] <= textos.Count ? textos[s[onde] - 1] : "";
            int Palavra(ReadOnlySpan<byte> s, int onde) => onde + 1 < s.Length ? s[onde] | s[onde + 1] << 8 : 0;

            int codigo = Palavra(parte, 0x0C);
            long bytes = codigo switch
            {
                0 or 0xFFFF => 0, // encaixe vazio ou tamanho desconhecido
                0x7FFF when tamanho >= 0x20 => (long)(BitConverter.ToUInt32(parte[0x1C..]) & 0x7FFFFFFF) << 20,
                _ => (codigo & 0x8000) != 0 ? (long)(codigo & 0x7FFF) << 10 : (long)codigo << 20,
            };
            if (bytes == 0) continue;
            int mhz = Palavra(parte, 0x20) is > 0 and var configurada ? configurada : Palavra(parte, 0x15);
            // Algumas placas repetem o nome do encaixe nos dois canais: o "banco" desempata.
            string posicao = string.Join(" · ", new[] { Texto(parte, 0x10), Texto(parte, 0x11) }.Where(t => t.Length > 0));
            pentes.Add(new Pente(posicao, Texto(parte, 0x17), Texto(parte, 0x1A), bytes, mhz, Palavra(parte, 0x15)));
        }
        return pentes;
    }

    // ----- discos -----

    public static List<Disco> Discos()
    {
        string powershell = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe");
        // Sem aspas dentro do comando: elas se perdem na passagem para o PowerShell.
        var (codigo, saida) = Comando.Rodar(powershell,
            "-NoProfile -NonInteractive -Command \"Get-PhysicalDisk | ForEach-Object { [pscustomobject]@{ N = [string]$_.FriendlyName; T = [string]$_.MediaType; B = $_.Size; L = [string]$_.BusType } } | ConvertTo-Json -Compress\"");
        if (codigo != 0 || saida.Trim().Length == 0) return [];
        try { return LerDiscos(saida); }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException) { return []; }
    }

    public static List<Disco> LerDiscos(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var itens = doc.RootElement.ValueKind == JsonValueKind.Array ? doc.RootElement.EnumerateArray().ToList() : [doc.RootElement];
        return itens.Select(d =>
        {
            string midia = d.GetProperty("T").GetString() ?? "", barramento = d.GetProperty("L").GetString() ?? "";
            string tipo = barramento == "NVMe" ? "SSD NVMe" : barramento == "USB" ? "USB" : midia is "SSD" or "HDD" ? midia : "Disco";
            return new Disco((d.GetProperty("N").GetString() ?? "").Trim(), tipo, d.GetProperty("B").GetInt64());
        }).OrderByDescending(d => d.Bytes).ToList();
    }

    // ----- monitores -----

    public static List<Tela> Monitores()
    {
        var telas = new List<Tela>();
        var nomes = NomesDosMonitores();
        var adaptador = new DisplayDevice { cb = Marshal.SizeOf<DisplayDevice>() };
        for (uint i = 0; EnumDisplayDevices(null, i, ref adaptador, 0); i++, adaptador.cb = Marshal.SizeOf<DisplayDevice>())
        {
            if ((adaptador.StateFlags & 1) == 0) continue; // sem tela ligada
            var atual = NovoModo();
            if (!EnumDisplaySettings(adaptador.DeviceName, -1, ref atual)) continue;
            uint maximo = atual.dmDisplayFrequency;
            var modo = NovoModo();
            for (int m = 0; EnumDisplaySettings(adaptador.DeviceName, m, ref modo); m++)
                if (modo.dmPelsWidth == atual.dmPelsWidth && modo.dmPelsHeight == atual.dmPelsHeight)
                    maximo = Math.Max(maximo, modo.dmDisplayFrequency);
            telas.Add(new Tela(nomes.GetValueOrDefault(adaptador.DeviceName, "Monitor"), (int)atual.dmPelsWidth, (int)atual.dmPelsHeight,
                               (int)atual.dmDisplayFrequency, (int)maximo, (adaptador.StateFlags & 4) != 0, adaptador.DeviceString));
        }
        return telas.OrderByDescending(t => t.Principal).ToList();
    }

    /// <summary>"\\.\DISPLAY1" → nome que o próprio monitor informa.</summary>
    private static Dictionary<string, string> NomesDosMonitores()
    {
        var nomes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        const uint soAtivos = 2;
        if (GetDisplayConfigBufferSizes(soAtivos, out uint caminhos, out uint modos) != 0) return nomes;
        // DISPLAYCONFIG_PATH_INFO tem 72 bytes e DISPLAYCONFIG_MODE_INFO, 64: lidos como bytes crus.
        var listaDeCaminhos = new byte[caminhos * 72];
        var listaDeModos = new byte[modos * 64];
        if (QueryDisplayConfig(soAtivos, ref caminhos, listaDeCaminhos, ref modos, listaDeModos, IntPtr.Zero) != 0) return nomes;

        byte[]? Perguntar(int tipo, int tamanho, ReadOnlySpan<byte> adaptadorEId)
        {
            var pedido = new byte[tamanho];
            BitConverter.TryWriteBytes(pedido.AsSpan(0), tipo);
            BitConverter.TryWriteBytes(pedido.AsSpan(4), tamanho);
            adaptadorEId.CopyTo(pedido.AsSpan(8)); // LUID (8) + id (4)
            return DisplayConfigGetDeviceInfo(pedido) == 0 ? pedido : null;
        }
        static string Texto(byte[] dados, int inicio, int caracteres) =>
            Encoding.Unicode.GetString(dados, inicio, caracteres * 2).Split('\0')[0].Trim();

        for (int i = 0; i < caminhos; i++)
        {
            var caminho = listaDeCaminhos.AsSpan(i * 72, 72);
            var origem = Perguntar(1, 84, caminho[..12]);
            var destino = Perguntar(2, 420, caminho.Slice(20, 12));
            if (origem == null || destino == null) continue;
            string nome = Texto(destino, 36, 64);
            if (nome.Length > 0) nomes[Texto(origem, 20, 32)] = nome;
        }
        return nomes;
    }

    private static DEVMODE NovoModo() => new() { dmSize = (ushort)Marshal.SizeOf<DEVMODE>() };

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DisplayDevice
    {
        public int cb;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceString;
        public int StateFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceID;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceKey;
    }

    [StructLayout(LayoutKind.Explicit, Size = 220, CharSet = CharSet.Unicode)]
    private struct DEVMODE
    {
        [FieldOffset(68)] public ushort dmSize;
        [FieldOffset(172)] public uint dmPelsWidth;
        [FieldOffset(176)] public uint dmPelsHeight;
        [FieldOffset(184)] public uint dmDisplayFrequency;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Energia { public byte Tomada, BatteryFlag, Percentual, Reserva; public int Resta, Total; }

    [DllImport("kernel32.dll")] private static extern bool GetSystemPowerStatus(out Energia energia);
    [DllImport("kernel32.dll")] private static extern uint GetSystemFirmwareTable(uint provedor, uint tabela, byte[]? saida, uint tamanho);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool EnumDisplayDevices(string? dispositivo, uint i, ref DisplayDevice d, uint opcoes);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool EnumDisplaySettings(string dispositivo, int modo, ref DEVMODE d);
    [DllImport("user32.dll")] private static extern int GetDisplayConfigBufferSizes(uint opcoes, out uint caminhos, out uint modos);
    [DllImport("user32.dll")] private static extern int QueryDisplayConfig(uint opcoes, ref uint nCaminhos, byte[] caminhos, ref uint nModos, byte[] modos, IntPtr topologia);
    [DllImport("user32.dll")] private static extern int DisplayConfigGetDeviceInfo(byte[] pedido);
}

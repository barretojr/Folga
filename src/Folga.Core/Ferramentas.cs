// Catálogo por winget e teste de velocidade inspirados em AppInstaller.cs e NetworkTest.cs do ResetExplode (MIT, © Gustavo).
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Folga.Core;

/// <summary>Boost: só ajustes reversíveis, sem administrador e sem efeito colateral que a pessoa sinta falta.</summary>
public static class Boost
{
    private static readonly string[] Ids =
    [
        "energia", "modo-jogo", "sem-gravacao", "sem-sugestoes", "sem-id-anuncio", "sem-experiencias", "inicio-rapido", "extensoes",
    ];

    public static readonly Otimizacao[] Recomendados = Ids.Select(id => Otimizador.Todas.Single(o => o.Id == id)).ToArray();

    public static int Pontos(Otimizador o) => (int)Math.Round(100.0 * Recomendados.Count(o.Ligada) / Recomendados.Length);

    /// <returns>títulos que o Windows não deixou aplicar</returns>
    public static List<string> Aplicar(Otimizador o)
    {
        var falhas = new List<string>();
        foreach (var item in Recomendados.Where(i => !o.Ligada(i)))
        {
            try { o.Aplicar(item); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException) { falhas.Add(item.Titulo); }
        }
        return falhas;
    }

    public static int Desfazer(Otimizador o) => Recomendados.Count(o.Desfazer);
}

public sealed record AppParaInstalar(string Id, string Nome, string Grupo);

public static class Instalador
{
    public static readonly AppParaInstalar[] Catalogo =
    [
        new("Google.Chrome", "Google Chrome", "Navegadores"), new("Mozilla.Firefox", "Firefox", "Navegadores"),
        new("Brave.Brave", "Brave", "Navegadores"), new("Opera.OperaGX", "Opera GX", "Navegadores"),
        new("Valve.Steam", "Steam", "Jogos"), new("EpicGames.EpicGamesLauncher", "Epic Games", "Jogos"),
        new("Discord.Discord", "Discord", "Conversa"), new("Telegram.TelegramDesktop", "Telegram", "Conversa"),
        new("7zip.7zip", "7-Zip", "Utilitários"), new("RARLab.WinRAR", "WinRAR", "Utilitários"),
        new("Notepad++.Notepad++", "Notepad++", "Utilitários"), new("Microsoft.PowerToys", "PowerToys", "Utilitários"),
        new("Skillbrains.Lightshot", "Lightshot", "Utilitários"), new("ShareX.ShareX", "ShareX", "Utilitários"),
        new("VideoLAN.VLC", "VLC", "Mídia"), new("Spotify.Spotify", "Spotify", "Mídia"),
        new("OBSProject.OBSStudio", "OBS Studio", "Mídia"),
        new("Microsoft.VisualStudioCode", "VS Code", "Desenvolvimento"), new("Git.Git", "Git", "Desenvolvimento"),
        new("OpenJS.NodeJS.LTS", "Node.js LTS", "Desenvolvimento"), new("Python.Python.3.13", "Python 3.13", "Desenvolvimento"),
        new("REALiX.HWiNFO", "HWiNFO", "Hardware"), new("CPUID.CPU-Z", "CPU-Z", "Hardware"),
        new("TechPowerUp.GPU-Z", "GPU-Z", "Hardware"), new("CrystalDewWorld.CrystalDiskInfo", "CrystalDiskInfo", "Hardware"),
        new("namazso.PawnIO", "PawnIO (temperatura da CPU)", "Hardware"),
    ];

    /// <summary>
    /// Como administrador usa o winget de dentro de Arquivos de Programas: o atalho em %LocalAppData% pode ser
    /// trocado por qualquer programa.
    /// </summary>
    public static string? Winget()
    {
        if (!Environment.IsPrivilegedProcess)
        {
            string atalho = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                                         @"Microsoft\WindowsApps\winget.exe");
            return File.Exists(atalho) ? atalho : null;
        }
        try
        {
            string apps = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "WindowsApps");
            return Directory.GetDirectories(apps, "Microsoft.DesktopAppInstaller_*_x64__8wekyb3d8bbwe")
                            .OrderByDescending(d => d).Select(d => Path.Combine(d, "winget.exe")).FirstOrDefault(File.Exists);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
    }

    /// <summary>Comando para o cmd. Só aceita ids do catálogo.</summary>
    public static string ComandoInstalar(string winget, IEnumerable<AppParaInstalar> apps) =>
        string.Join(" & ", apps.Where(Catalogo.Contains).Select(a =>
            $"\"{winget}\" install --id {a.Id} --exact --source winget --accept-source-agreements --accept-package-agreements"));

    public static string ComandoAtualizar(string winget) =>
        $"\"{winget}\" upgrade --all --source winget --accept-source-agreements --accept-package-agreements";
}

public sealed record Reparo(string Titulo, string Descricao, string Comando, bool PrecisaAdmin);

/// <summary>Reparos com as ferramentas do próprio Windows, numa janela visível para acompanhar o resultado.</summary>
public static class Reparos
{
    private static string S(string exe) => $"\"{Path.Combine(Environment.SystemDirectory, exe)}\"";

    public static readonly Reparo[] Todos =
    [
        new("Reparo completo (DISM + SFC)", "Conserta a imagem do Windows e depois os arquivos do sistema. Pode levar 30 minutos.",
            $"{S("Dism.exe")} /Online /Cleanup-Image /RestoreHealth & {S("sfc.exe")} /scannow", true),
        new("Só verificar arquivos do sistema (SFC)", "Procura e corrige arquivos corrompidos do Windows.", $"{S("sfc.exe")} /scannow", true),
        new("Verificar a imagem do Windows (DISM)", "Só diagnostica, sem mudar nada.", $"{S("Dism.exe")} /Online /Cleanup-Image /ScanHealth", true),
        new("Verificar o disco C: (CHKDSK)", "Verificação com o Windows ligado.", $"{S("chkdsk.exe")} C: /scan", true),
        new("Limpar cache de DNS", "Resolve sites que não abrem depois de trocar de rede ou DNS.", $"{S("ipconfig.exe")} /flushdns", false),
    ];

    /// <summary>Abre um Prompt visível com o comando. Se precisar, o Windows pede permissão de administrador.</summary>
    public static void Abrir(string comando, bool precisaAdmin)
    {
        var inicio = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"), $"/k \"{comando}\"")
        {
            UseShellExecute = true,
            WorkingDirectory = Environment.SystemDirectory,
        };
        if (precisaAdmin && !Environment.IsPrivilegedProcess) inicio.Verb = "runas";
        Process.Start(inicio)?.Dispose();
    }
}

/// <summary>Velocidade de download e upload usando o servidor público speed.cloudflare.com. Nada é gravado no disco.</summary>
public static class Velocidade
{
    public static async Task<double> Medir(bool upload, int segundos = 8, CancellationToken ct = default)
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(segundos + 10) };
        using var prazo = CancellationTokenSource.CreateLinkedTokenSource(ct);
        prazo.CancelAfter(TimeSpan.FromSeconds(segundos));
        long total = 0;
        var relogio = Stopwatch.StartNew();
        var carga = new byte[upload ? 1_000_000 : 0];
        await Task.WhenAll(Enumerable.Range(0, upload ? 3 : 4).Select(async _ =>
        {
            var buffer = new byte[81920];
            try
            {
                while (!prazo.IsCancellationRequested)
                {
                    if (upload)
                    {
                        using var r = await http.PostAsync("https://speed.cloudflare.com/__up", new ByteArrayContent(carga), prazo.Token);
                        r.EnsureSuccessStatusCode();
                        Interlocked.Add(ref total, carga.Length);
                    }
                    else
                    {
                        using var r = await http.GetAsync("https://speed.cloudflare.com/__down?bytes=25000000",
                                                          HttpCompletionOption.ResponseHeadersRead, prazo.Token);
                        r.EnsureSuccessStatusCode();
                        await using var fluxo = await r.Content.ReadAsStreamAsync(prazo.Token);
                        int n;
                        while ((n = await fluxo.ReadAsync(buffer, prazo.Token)) > 0) Interlocked.Add(ref total, n);
                    }
                }
            }
            catch (Exception e) when (e is OperationCanceledException or HttpRequestException or IOException) { }
        }));
        ct.ThrowIfCancellationRequested();
        return total * 8 / 1e6 / relogio.Elapsed.TotalSeconds; // megabits por segundo
    }
}

public static class Monitores
{
    /// <summary>Hertz em uso e o máximo na resolução atual, na tela principal.</summary>
    public static (int Atual, int Maximo, int Largura, int Altura) Principal()
    {
        var atual = new DEVMODE { dmSize = (ushort)Marshal.SizeOf<DEVMODE>() };
        if (!EnumDisplaySettings(null, -1, ref atual)) return (0, 0, 0, 0);
        int maximo = (int)atual.dmDisplayFrequency;
        var modo = atual;
        for (int i = 0; EnumDisplaySettings(null, i, ref modo); i++)
            if (modo.dmPelsWidth == atual.dmPelsWidth && modo.dmPelsHeight == atual.dmPelsHeight)
                maximo = Math.Max(maximo, (int)modo.dmDisplayFrequency);
        return ((int)atual.dmDisplayFrequency, maximo, (int)atual.dmPelsWidth, (int)atual.dmPelsHeight);
    }

    /// <summary>Taxa padrão de mouse mais próxima do que foi medido.</summary>
    public static int TaxaDoMouse(double eventosPorSegundo) =>
        new[] { 125, 250, 500, 1000, 2000, 4000, 8000 }.MinBy(t => Math.Abs(Math.Log(Math.Max(1, eventosPorSegundo) / t)));

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DEVMODE
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
        public ushort dmSpecVersion, dmDriverVersion, dmSize, dmDriverExtra;
        public uint dmFields;
        public int dmPositionX, dmPositionY;
        public uint dmDisplayOrientation, dmDisplayFixedOutput;
        public short dmColor, dmDuplex, dmYResolution, dmTTOption, dmCollate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
        public ushort dmLogPixels;
        public uint dmBitsPerPel, dmPelsWidth, dmPelsHeight, dmDisplayFlags, dmDisplayFrequency, dmICMMethod, dmICMIntent,
                    dmMediaType, dmDitherType, dmReserved1, dmReserved2, dmPanningWidth, dmPanningHeight;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool EnumDisplaySettings(string? dispositivo, int modo, ref DEVMODE dados);
}

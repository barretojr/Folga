// Boost, instalação pelo winget, reparos do Windows, velocidade da internet, monitor e mouse.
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
        new("Vivaldi.Vivaldi", "Vivaldi", "Navegadores"),

        new("Valve.Steam", "Steam", "Jogos"), new("EpicGames.EpicGamesLauncher", "Epic Games", "Jogos"),
        new("Blizzard.BattleNet", "Battle.net", "Jogos"), new("ElectronicArts.EADesktop", "EA app", "Jogos"),
        new("Ubisoft.Connect", "Ubisoft Connect", "Jogos"), new("GOG.Galaxy", "GOG Galaxy", "Jogos"),
        new("Playnite.Playnite", "Playnite", "Jogos"),

        new("Discord.Discord", "Discord", "Conversa"), new("Telegram.TelegramDesktop", "Telegram", "Conversa"),
        new("TeamSpeakSystems.TeamSpeakClient", "TeamSpeak", "Conversa"), new("Zoom.Zoom", "Zoom", "Conversa"),
        new("Microsoft.Teams", "Microsoft Teams", "Conversa"), new("SlackTechnologies.Slack", "Slack", "Conversa"),
        new("Mozilla.Thunderbird", "Thunderbird (e-mail)", "Conversa"),

        new("7zip.7zip", "7-Zip", "Utilitários"), new("RARLab.WinRAR", "WinRAR", "Utilitários"),
        new("Notepad++.Notepad++", "Notepad++", "Utilitários"), new("Microsoft.PowerToys", "PowerToys", "Utilitários"),
        new("voidtools.Everything", "Everything (busca)", "Utilitários"), new("Skillbrains.Lightshot", "Lightshot", "Utilitários"),
        new("ShareX.ShareX", "ShareX", "Utilitários"), new("Greenshot.Greenshot", "Greenshot", "Utilitários"),
        new("qBittorrent.qBittorrent", "qBittorrent", "Utilitários"), new("RevoUninstaller.RevoUninstaller", "Revo Uninstaller", "Utilitários"),
        new("WinDirStat.WinDirStat", "WinDirStat", "Utilitários"), new("Rufus.Rufus", "Rufus (pendrive)", "Utilitários"),

        new("VideoLAN.VLC", "VLC", "Mídia"), new("Spotify.Spotify", "Spotify", "Mídia"),
        new("OBSProject.OBSStudio", "OBS Studio", "Mídia"), new("Audacity.Audacity", "Audacity", "Mídia"),
        new("HandBrake.HandBrake", "HandBrake", "Mídia"), new("GIMP.GIMP.3", "GIMP", "Mídia"),
        new("KDE.Krita", "Krita", "Mídia"),

        new("TheDocumentFoundation.LibreOffice", "LibreOffice", "Documentos"), new("Adobe.Acrobat.Reader.64-bit", "Adobe Reader", "Documentos"),
        new("SumatraPDF.SumatraPDF", "Sumatra PDF", "Documentos"), new("Notion.Notion", "Notion", "Documentos"),
        new("Obsidian.Obsidian", "Obsidian", "Documentos"),

        new("Google.GoogleDrive", "Google Drive", "Nuvem, acesso e segurança"), new("Dropbox.Dropbox", "Dropbox", "Nuvem, acesso e segurança"),
        new("AnyDesk.AnyDesk", "AnyDesk", "Nuvem, acesso e segurança"), new("TeamViewer.TeamViewer", "TeamViewer", "Nuvem, acesso e segurança"),
        new("Bitwarden.Bitwarden", "Bitwarden (senhas)", "Nuvem, acesso e segurança"), new("Malwarebytes.Malwarebytes", "Malwarebytes", "Nuvem, acesso e segurança"),

        new("Microsoft.VisualStudioCode", "VS Code", "Desenvolvimento"), new("Git.Git", "Git", "Desenvolvimento"),
        new("GitHub.GitHubDesktop", "GitHub Desktop", "Desenvolvimento"), new("OpenJS.NodeJS.LTS", "Node.js LTS", "Desenvolvimento"),
        new("Python.Python.3.13", "Python 3.13", "Desenvolvimento"), new("Microsoft.DotNet.SDK.8", ".NET 8 SDK", "Desenvolvimento"),
        new("Docker.DockerDesktop", "Docker Desktop", "Desenvolvimento"), new("Postman.Postman", "Postman", "Desenvolvimento"),
        new("Microsoft.WindowsTerminal", "Windows Terminal", "Desenvolvimento"), new("Microsoft.PowerShell", "PowerShell 7", "Desenvolvimento"),

        new("Microsoft.VCRedist.2015+.x64", "Visual C++ 2015-2022", "Componentes que jogos pedem"),
        new("Microsoft.DirectX", "DirectX", "Componentes que jogos pedem"),
        new("Microsoft.DotNet.DesktopRuntime.8", ".NET 8 Desktop", "Componentes que jogos pedem"),
        new("Oracle.JavaRuntimeEnvironment", "Java", "Componentes que jogos pedem"),

        new("REALiX.HWiNFO", "HWiNFO", "Hardware e periféricos"), new("CPUID.CPU-Z", "CPU-Z", "Hardware e periféricos"),
        new("TechPowerUp.GPU-Z", "GPU-Z", "Hardware e periféricos"), new("CrystalDewWorld.CrystalDiskInfo", "CrystalDiskInfo", "Hardware e periféricos"),
        new("CrystalDewWorld.CrystalDiskMark", "CrystalDiskMark", "Hardware e periféricos"), new("Guru3D.Afterburner", "MSI Afterburner", "Hardware e periféricos"),
        new("Wagnardsoft.DisplayDriverUninstaller", "DDU (driver de vídeo)", "Hardware e periféricos"), new("Logitech.GHUB", "Logitech G HUB", "Hardware e periféricos"),
        new("Corsair.iCUE.5", "Corsair iCUE", "Hardware e periféricos"), new("Elgato.StreamDeck", "Elgato Stream Deck", "Hardware e periféricos"),
        new("namazso.PawnIO", "PawnIO (sensores)", "Hardware e periféricos"),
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

    /// <summary>Ids dos pacotes num arquivo do "winget export".</summary>
    public static HashSet<string> IdsDoExport(string json)
    {
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using var doc = System.Text.Json.JsonDocument.Parse(json);
        foreach (var fonte in doc.RootElement.GetProperty("Sources").EnumerateArray())
            foreach (var pacote in fonte.GetProperty("Packages").EnumerateArray())
                if (pacote.GetProperty("PackageIdentifier").GetString() is { } id) ids.Add(id);
        return ids;
    }

    /// <summary>O que o winget reconhece como instalado neste PC. null = não deu para saber.</summary>
    public static async Task<HashSet<string>?> Instalados()
    {
        if (Winget() is not { } winget) return null;
        string arquivo = Path.Combine(Config.Pasta, "instalados.json");
        try
        {
            Directory.CreateDirectory(Config.Pasta);
            if (!Config.PodeGravar(arquivo)) return null;
            File.Delete(arquivo);
            var inicio = new ProcessStartInfo(winget, $"export -o \"{arquivo}\" --source winget --accept-source-agreements --disable-interactivity")
            {
                UseShellExecute = false, CreateNoWindow = true,
            };
            using var processo = Process.Start(inicio);
            if (processo == null) return null;
            using var prazo = new CancellationTokenSource(TimeSpan.FromSeconds(90));
            try { await processo.WaitForExitAsync(prazo.Token); }
            catch (OperationCanceledException) { processo.Kill(entireProcessTree: true); return null; }
            return File.Exists(arquivo) ? IdsDoExport(await File.ReadAllTextAsync(arquivo)) : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception
                                      or System.Text.Json.JsonException or KeyNotFoundException or InvalidOperationException)
        {
            return null;
        }
    }

    /// <summary>
    /// Comando para o cmd. Só aceita ids do catálogo. Um laço só, porque repetir o comando por app passaria
    /// do limite de 8191 caracteres do cmd quando muitos estão marcados.
    /// </summary>
    public static string ComandoInstalar(string winget, IEnumerable<AppParaInstalar> apps) =>
        $"for %a in ({string.Join(" ", apps.Where(Catalogo.Contains).Select(a => a.Id))}) do " +
        $"\"{winget}\" install --id %a --exact --source winget --accept-source-agreements --accept-package-agreements";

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
        new("Limpar componentes antigos do Windows", "Apaga versões substituídas por atualizações. Libera espaço, pode demorar, e elas deixam de poder ser desinstaladas.",
            $"{S("Dism.exe")} /Online /Cleanup-Image /StartComponentCleanup", true),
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

/// <summary>Velocidade da internet com o servidor de teste público da Cloudflare. Nada é gravado em disco.</summary>
public static class Velocidade
{
    private const string Servidor = "https://speed.cloudflare.com/";
    private const int Conexoes = 4, Bloco = 25_000_000, Envio = 4_000_000;

    /// <returns>megabits por segundo, ou 0 quando não deu para falar com o servidor</returns>
    public static async Task<double> Medir(bool upload, int segundos = 8, CancellationToken ct = default)
    {
        using var cliente = new HttpClient { BaseAddress = new Uri(Servidor), Timeout = TimeSpan.FromSeconds(segundos + 15) };
        cliente.DefaultRequestHeaders.UserAgent.ParseAdd("Folga");
        using var prazo = CancellationTokenSource.CreateLinkedTokenSource(ct);
        prazo.CancelAfter(TimeSpan.FromSeconds(segundos));

        long bytes = 0;
        var relogio = Stopwatch.StartNew();

        // Várias conexões juntas: uma só não enche uma internet rápida.
        async Task Puxar()
        {
            var sobra = new byte[81920];
            while (!prazo.IsCancellationRequested)
            {
                using var resposta = await cliente.GetAsync($"__down?bytes={Bloco}", HttpCompletionOption.ResponseHeadersRead, prazo.Token);
                resposta.EnsureSuccessStatusCode();
                await using var fluxo = await resposta.Content.ReadAsStreamAsync(prazo.Token);
                int lidos;
                while ((lidos = await fluxo.ReadAsync(sobra, prazo.Token)) > 0) Interlocked.Add(ref bytes, lidos);
            }
        }

        async Task Empurrar()
        {
            var carga = new byte[Envio];
            while (!prazo.IsCancellationRequested)
            {
                using var conteudo = new ByteArrayContent(carga);
                using var resposta = await cliente.PostAsync("__up", conteudo, prazo.Token);
                resposta.EnsureSuccessStatusCode();
                Interlocked.Add(ref bytes, carga.Length); // só conta o que o servidor confirmou
            }
        }

        async Task Conexao()
        {
            try { await (upload ? Empurrar() : Puxar()); }
            catch (Exception e) when (e is HttpRequestException or OperationCanceledException or IOException) { }
        }

        await Task.WhenAll(Enumerable.Range(0, Conexoes).Select(_ => Conexao()));
        ct.ThrowIfCancellationRequested();
        return Interlocked.Read(ref bytes) * 8 / 1e6 / Math.Max(0.001, relogio.Elapsed.TotalSeconds);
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

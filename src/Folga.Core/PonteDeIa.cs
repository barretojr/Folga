using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;

namespace Folga.Core;

public static class PonteDeIa
{
    private sealed record Conexao(string? Erro);

    public static async Task<RespostaDeIa> Perguntar(PedidoDeIa pedido, string executavel, CancellationToken ct = default)
    {
        if (!Environment.IsPrivilegedProcess) return await Ia.Perguntar(pedido, ct);
        try
        {
            return await PeloAjudante<RespostaDeIa>(executavel, "perguntar", pedido, TimeSpan.FromMinutes(4), ct)
                   ?? Ia.Falha(pedido, "O ajudante da IA não devolveu resposta.");
        }
        catch (Exception e) when (e is IOException or Win32Exception or UnauthorizedAccessException or JsonException or InvalidOperationException or OperationCanceledException)
        {
            return Ia.Falha(pedido, "Não consegui rodar a IA sem permissão de administrador: " + e.Message);
        }
    }

    public static async Task<string?> ConectarClaudeCode(string executavel, CancellationToken ct = default)
    {
        var comando = ConexaoComIa.ComandoPara(executavel);
        if (!Environment.IsPrivilegedProcess) return await Ia.ConectarClaudeCode(comando, ct);
        try
        {
            return await PeloAjudante<Conexao>(executavel, "conectar", comando, TimeSpan.FromMinutes(2), ct) is { } c ? c.Erro : "O ajudante não respondeu.";
        }
        catch (Exception e) when (e is IOException or Win32Exception or UnauthorizedAccessException or JsonException or InvalidOperationException or OperationCanceledException)
        {
            return "Não consegui conectar: " + e.Message;
        }
    }

    public static async Task<int> Atender(string acao, string arquivoDoPedido, string arquivoDaResposta)
    {
        string entrada = await File.ReadAllTextAsync(arquivoDoPedido);
        object resposta;
        if (acao == "perguntar" && JsonSerializer.Deserialize<PedidoDeIa>(entrada) is { Texto: not null } pedido)
            resposta = await Ia.Perguntar(pedido);
        else if (acao == "conectar" && JsonSerializer.Deserialize<ComandoDoMcp>(entrada) is { Programa: not null } comando)
            resposta = new Conexao(await Ia.ConectarClaudeCode(comando));
        else return 2;
        await File.WriteAllTextAsync(arquivoDaResposta, JsonSerializer.Serialize(resposta, resposta.GetType()));
        return 0;
    }

    private static async Task<T?> PeloAjudante<T>(string executavel, string acao, object pedido, TimeSpan prazo, CancellationToken ct)
        where T : class
    {
        string pasta = Path.Combine(Config.Pasta, "ia");
        Directory.CreateDirectory(pasta);
        string id = Guid.NewGuid().ToString("N");
        string entrada = Path.Combine(pasta, $"pedido-{id}.json"), saida = Path.Combine(pasta, $"resposta-{id}.json");
        if (!Config.PodeGravar(entrada)) throw new IOException("A pasta de dados do Folga é um link.");
        try
        {
            await File.WriteAllTextAsync(entrada, JsonSerializer.Serialize(pedido, pedido.GetType()), ct);
            var comando = ConexaoComIa.ComandoPara(executavel);
            string[] argumentos = comando.Argumentos.Length == 0 ? ["--ponte", acao, entrada, saida] : ["--ia", acao, entrada, saida];
            using var processo = AbrirSemAdministrador(comando.Programa, argumentos);
            using var limite = CancellationTokenSource.CreateLinkedTokenSource(ct);
            limite.CancelAfter(prazo);
            await processo.WaitForExitAsync(limite.Token);
            return File.Exists(saida) ? JsonSerializer.Deserialize<T>(await File.ReadAllTextAsync(saida, ct)) : null;
        }
        finally
        {
            foreach (var arquivo in new[] { entrada, saida })
            {
                try { File.Delete(arquivo); }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            }
        }
    }

    public static Process AbrirSemAdministrador(string programa, IReadOnlyList<string> argumentos)
    {
        IntPtr processoDoShell = IntPtr.Zero, tokenDoShell = IntPtr.Zero, token = IntPtr.Zero;
        try
        {
            IntPtr janela = GetShellWindow();
            if (janela == IntPtr.Zero) throw new InvalidOperationException("A área de trabalho do Windows não está aberta.");
            GetWindowThreadProcessId(janela, out int dono);
            processoDoShell = OpenProcess(0x1000, false, dono);
            if (processoDoShell == IntPtr.Zero || !OpenProcessToken(processoDoShell, 0x0002, out tokenDoShell)) throw new Win32Exception();
            if (!DuplicateTokenEx(tokenDoShell, 0x018B, IntPtr.Zero, 2, 1, out token)) throw new Win32Exception();

            var linha = new StringBuilder($"\"{programa}\"");
            foreach (var a in argumentos) linha.Append($" \"{a}\"");
            var inicio = new StartupInfo { cb = Marshal.SizeOf<StartupInfo>(), dwFlags = 1, wShowWindow = 0 };
            if (!CreateProcessWithTokenW(token, 0, null, linha, 0, IntPtr.Zero, Path.GetDirectoryName(programa), ref inicio, out var criado))
                throw new Win32Exception();
            try { return Process.GetProcessById(criado.dwProcessId); }
            finally
            {
                CloseHandle(criado.hThread);
                CloseHandle(criado.hProcess);
            }
        }
        finally
        {
            foreach (var h in new[] { token, tokenDoShell, processoDoShell })
                if (h != IntPtr.Zero) CloseHandle(h);
        }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct StartupInfo
    {
        public int cb;
        public IntPtr lpReserved, lpDesktop, lpTitle;
        public int dwX, dwY, dwXSize, dwYSize, dwXCountChars, dwYCountChars, dwFillAttribute, dwFlags;
        public short wShowWindow, cbReserved2;
        public IntPtr lpReserved2, hStdInput, hStdOutput, hStdError;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ProcessInformation
    {
        public IntPtr hProcess, hThread;
        public int dwProcessId, dwThreadId;
    }

    [DllImport("user32.dll")] private static extern IntPtr GetShellWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr janela, out int processo);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr OpenProcess(int acesso, bool herdar, int processo);
    [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr h);
    [DllImport("advapi32.dll", SetLastError = true)] private static extern bool OpenProcessToken(IntPtr processo, uint acesso, out IntPtr token);
    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool DuplicateTokenEx(IntPtr token, uint acesso, IntPtr atributos, int nivel, int tipo, out IntPtr novo);
    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool CreateProcessWithTokenW(IntPtr token, int logon, string? programa, StringBuilder linha, int opcoes,
        IntPtr ambiente, string? pasta, ref StartupInfo inicio, out ProcessInformation criado);
}

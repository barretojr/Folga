using System.Runtime.InteropServices;
using System.Text;

namespace Folga.Core;

/// <summary>Retrato da memória: física (em uso) e reservada pelos programas (commit).</summary>
public sealed record Memoria(long Total, long Disponivel, long Reservada, long LimiteReservada)
{
    public long EmUso => Total - Disponivel;
    public double FracaoUso => Total > 0 ? (double)EmUso / Total : 0;
    public double FracaoReservada => LimiteReservada > 0 ? (double)Reservada / LimiteReservada : 0;

    public static Memoria Ler()
    {
        var p = new PERFORMANCE_INFORMATION { cb = (uint)Marshal.SizeOf<PERFORMANCE_INFORMATION>() };
        if (!GetPerformanceInfo(ref p, p.cb)) return new Memoria(0, 0, 0, 0);
        long pagina = (long)p.PageSize;
        return new Memoria((long)p.PhysicalTotal * pagina, (long)p.PhysicalAvailable * pagina,
                           (long)p.CommitTotal * pagina, (long)p.CommitLimit * pagina);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PERFORMANCE_INFORMATION
    {
        public uint cb;
        public nuint CommitTotal, CommitLimit, CommitPeak, PhysicalTotal, PhysicalAvailable, SystemCache,
                     KernelTotal, KernelPaged, KernelNonpaged, PageSize;
        public uint HandleCount, ProcessCount, ThreadCount;
    }

    [DllImport("psapi.dll", SetLastError = true)]
    private static extern bool GetPerformanceInfo(ref PERFORMANCE_INFORMATION info, uint size);
}

/// <summary>
/// Um processo. Privada = working set privado (a coluna "Memória" do Gerenciador de Tarefas);
/// Reservada = commit privado. CriadoEm identifica o processo mesmo se o Windows reaproveitar o PID.
/// </summary>
public sealed record Processo(int Id, int IdPai, int Sessao, string Imagem, long Privada, long Reservada, long CriadoEm)
{
    public string Nome => Imagem.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? Imagem[..^4] : Imagem;
}

public static class Processos
{
    /// <summary>Lista todos os processos de uma vez, sem abrir cada um (não precisa de administrador).</summary>
    public static List<Processo> Listar()
    {
        if (IntPtr.Size != 8) throw new PlatformNotSupportedException("O Folga é só 64 bits.");
        int tamanho = 1 << 20;
        for (int tentativa = 0; tentativa < 8; tentativa++)
        {
            IntPtr buffer = Marshal.AllocHGlobal(tamanho);
            try
            {
                int status = NtQuerySystemInformation(5 /* SystemProcessInformation */, buffer, tamanho, out int precisa);
                if (status == unchecked((int)0xC0000004)) { tamanho = Math.Max(precisa, tamanho) + (1 << 17); continue; }
                if (status != 0) throw new InvalidOperationException($"O Windows recusou a lista de processos (0x{status:X8}).");
                return Interpretar(buffer);
            }
            finally { Marshal.FreeHGlobal(buffer); }
        }
        throw new InvalidOperationException("Não foi possível listar os processos.");
    }

    // Posições dos campos de SYSTEM_PROCESS_INFORMATION em 64 bits (conferidas por teste).
    private static List<Processo> Interpretar(IntPtr buffer)
    {
        var lista = new List<Processo>(300);
        IntPtr atual = buffer;
        while (true)
        {
            int proximo = Marshal.ReadInt32(atual, 0);
            long privada = Marshal.ReadInt64(atual, 8);
            long criado = Marshal.ReadInt64(atual, 32);
            int bytesNome = (ushort)Marshal.ReadInt16(atual, 56);
            IntPtr ptrNome = Marshal.ReadIntPtr(atual, 64);
            int id = (int)Marshal.ReadInt64(atual, 80);
            int pai = (int)Marshal.ReadInt64(atual, 88);
            int sessao = Marshal.ReadInt32(atual, 100);
            long reservada = Marshal.ReadInt64(atual, 200);
            string nome = ptrNome == IntPtr.Zero ? "Idle" : Marshal.PtrToStringUni(ptrNome, bytesNome / 2);
            lista.Add(new Processo(id, pai, sessao, nome, privada, reservada, criado));
            if (proximo == 0) break;
            atual += proximo;
        }
        return lista;
    }

    /// <summary>Caminho do .exe; null quando o Windows não deixa consultar.</summary>
    public static string? Caminho(int id)
    {
        IntPtr h = OpenProcess(0x1000 /* QUERY_LIMITED_INFORMATION */, false, id);
        if (h == IntPtr.Zero) return null;
        try
        {
            var sb = new StringBuilder(1024);
            int tam = sb.Capacity;
            return QueryFullProcessImageName(h, 0, sb, ref tam) ? sb.ToString() : null;
        }
        finally { CloseHandle(h); }
    }

    [DllImport("ntdll.dll")] private static extern int NtQuerySystemInformation(int classe, IntPtr info, int tamanho, out int precisa);
    [DllImport("kernel32.dll")] private static extern IntPtr OpenProcess(uint acesso, bool herdar, int id);
    [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern bool QueryFullProcessImageName(IntPtr h, int flags, StringBuilder nome, ref int tamanho);
}

using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Folga.Core;

public static class TipoDeDisco
{
    private const uint ConsultarPropriedade = 0x002D1400;
    private const int PenalidadeDeBusca = 7;

    [StructLayout(LayoutKind.Sequential)]
    private struct Pergunta { public int Propriedade, Tipo; public byte Extra; }

    [StructLayout(LayoutKind.Sequential)]
    private struct Resposta { public uint Versao, Tamanho; public byte TemPenalidade; }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFileW(string nome, uint acesso, FileShare partilha, IntPtr seguranca, FileMode modo, uint opcoes, IntPtr molde);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool DeviceIoControl(SafeFileHandle h, uint codigo, ref Pergunta entrada, int tamanhoDaEntrada,
                                               out Resposta saida, int tamanhoDaSaida, out int devolvidos, IntPtr sobreposto);

    /// <summary>SSD (sem cabeça de leitura para mover). Na dúvida responde não: ler em paralelo atrapalha um HD.</summary>
    public static bool EhSsd(string caminho)
    {
        string? raiz = Path.GetPathRoot(Path.GetFullPath(caminho));
        if (raiz is not [var letra, ':', ..]) return false;
        // Acesso 0: só pergunta sobre o volume, não precisa de administrador.
        using var h = CreateFileW($@"\\.\{letra}:", 0, FileShare.ReadWrite, IntPtr.Zero, FileMode.Open, 0, IntPtr.Zero);
        if (h.IsInvalid) return false;
        var pergunta = new Pergunta { Propriedade = PenalidadeDeBusca };
        return DeviceIoControl(h, ConsultarPropriedade, ref pergunta, Marshal.SizeOf<Pergunta>(),
                               out var r, Marshal.SizeOf<Resposta>(), out _, IntPtr.Zero) && r.TemPenalidade == 0;
    }
}

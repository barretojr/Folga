using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;
using FILETIME = System.Runtime.InteropServices.ComTypes.FILETIME;

namespace Folga.Core;

public enum Remocao { Apagado, JaNaoExiste, Mantido, Falhou }

/// <summary>
/// Apaga pelo "handle": abre o objeto, confere o que realmente foi aberto e apaga esse mesmo objeto.
/// Trocar uma pasta por uma junção no meio do caminho não desvia a exclusão — essencial rodando como administrador.
/// </summary>
public static class RemocaoSegura
{
    private const uint Apagar = 0x00010000, LerAtributos = 0x80, Compartilhar = 7, Existente = 3;
    private const uint NaoSeguirLink = 0x00200000, AbrirPasta = 0x02000000;

    /// <summary>Caminho de verdade de uma pasta, já resolvidos os links; null se não der para abrir.</summary>
    public static string? CaminhoReal(string pasta)
    {
        using var h = CreateFileW(Longo(pasta), LerAtributos, Compartilhar, 0, Existente, AbrirPasta, 0);
        return h.IsInvalid ? null : CaminhoDoHandle(h);
    }

    /// <summary>Só apaga se o arquivo aberto estiver no caminho esperado e igual ao que foi analisado.</summary>
    public static Remocao Arquivo(string caminho, string realEsperado, long tamanho, DateTime modificadoUtc)
    {
        using var h = CreateFileW(Longo(caminho), Apagar | LerAtributos, Compartilhar, 0, Existente, NaoSeguirLink, 0);
        if (h.IsInvalid) return Marshal.GetLastWin32Error() is 2 or 3 ? Remocao.JaNaoExiste : Remocao.Falhou;
        if (!GetFileInformationByHandle(h, out var info)) return Remocao.Falhou;

        var atributos = (FileAttributes)info.Atributos;
        long tamanhoAgora = ((long)info.TamanhoAlto << 32) | info.TamanhoBaixo;
        long escrita = ((long)(uint)info.Escrita.dwHighDateTime << 32) | (uint)info.Escrita.dwLowDateTime;
        if ((atributos & (FileAttributes.ReparsePoint | FileAttributes.ReadOnly | FileAttributes.Directory)) != 0 ||
            Protecao.SoNaNuvem(atributos) || tamanhoAgora != tamanho || DateTime.FromFileTimeUtc(escrita) != modificadoUtc ||
            !Mesmo(CaminhoDoHandle(h), realEsperado))
            return Remocao.Mantido;

        return Marcar(h) ? Remocao.Apagado : Remocao.Falhou;
    }

    /// <summary>Remove uma pasta vazia (o Windows recusa se tiver algo dentro).</summary>
    public static bool PastaVazia(string caminho, string realEsperado)
    {
        using var h = CreateFileW(Longo(caminho), Apagar | LerAtributos, Compartilhar, 0, Existente, NaoSeguirLink | AbrirPasta, 0);
        if (h.IsInvalid || !GetFileInformationByHandle(h, out var info)) return false;
        var atributos = (FileAttributes)info.Atributos;
        if ((atributos & FileAttributes.Directory) == 0 || (atributos & FileAttributes.ReparsePoint) != 0) return false;
        return Mesmo(CaminhoDoHandle(h), realEsperado) && Marcar(h);
    }

    private static bool Mesmo(string? a, string b) =>
        a != null && Path.TrimEndingDirectorySeparator(a).Equals(Path.TrimEndingDirectorySeparator(b), StringComparison.OrdinalIgnoreCase);

    private static bool Marcar(SafeFileHandle h)
    {
        byte apagarAoFechar = 1;
        return SetFileInformationByHandle(h, 4 /* FileDispositionInfo */, ref apagarAoFechar, 1);
    }

    private static string Longo(string c) =>
        c.StartsWith(@"\\?\") ? c : c.StartsWith(@"\\") ? @"\\?\UNC\" + c[2..] : @"\\?\" + c;

    private static string? CaminhoDoHandle(SafeFileHandle h)
    {
        var sb = new StringBuilder(1024);
        int n = GetFinalPathNameByHandleW(h, sb, sb.Capacity, 0);
        if (n > sb.Capacity)
        {
            sb.EnsureCapacity(n + 1);
            n = GetFinalPathNameByHandleW(h, sb, sb.Capacity, 0);
        }
        if (n <= 0) return null;
        string c = sb.ToString();
        return c.StartsWith(@"\\?\UNC\") ? @"\\" + c[8..] : c.StartsWith(@"\\?\") ? c[4..] : c;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Informacao
    {
        public uint Atributos;
        public FILETIME Criacao, Acesso, Escrita;
        public uint Volume, TamanhoAlto, TamanhoBaixo, Links, IndiceAlto, IndiceBaixo;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFileW(string nome, uint acesso, uint compartilhar, nint seguranca, uint modo, uint opcoes, nint modelo);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetFileInformationByHandle(SafeFileHandle h, out Informacao info);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int GetFinalPathNameByHandleW(SafeFileHandle h, StringBuilder caminho, int tamanho, uint opcoes);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetFileInformationByHandle(SafeFileHandle h, int classe, ref byte dados, int tamanho);
}

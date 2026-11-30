using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Folga.Core;

public enum Remocao { Apagado, JaNaoExiste, Mantido, Falhou }

/// <summary>
/// Exclusão pelo identificador aberto: o objeto é aberto sem seguir o link final, examinado e marcado para sair
/// por esse mesmo identificador. Assim, o que foi conferido é exatamente o que é apagado.
/// </summary>
public static class RemocaoSegura
{
    private const uint AcessoApagar = 0x00010000, AcessoLerAtributos = 0x0080;
    private const uint AbrirExistente = 3, NaoSeguirLink = 0x00200000, PermitirPasta = 0x02000000;
    private const int InfoBasica = 0, InfoPadrao = 1, InfoExclusao = 4;
    private const int ArquivoNaoEncontrado = 2, CaminhoNaoEncontrado = 3;

    /// <summary>Onde a pasta está de verdade, com os links resolvidos; null se não der para abrir.</summary>
    public static string? CaminhoReal(string pasta)
    {
        using var aberta = Abrir(pasta, AcessoLerAtributos, FileShare.ReadWrite | FileShare.Delete, PermitirPasta);
        return aberta.IsInvalid ? null : CaminhoDe(aberta);
    }

    /// <summary>
    /// Apaga o arquivo só se ele estiver no caminho esperado, com o tamanho e a data vistos na análise, e não for
    /// link, somente leitura nem item só da nuvem. Arquivo que outro programa está gravando não é aberto.
    /// </summary>
    public static Remocao Arquivo(string caminho, string realEsperado, long tamanho, DateTime modificadoUtc)
    {
        using var aberto = Abrir(caminho, AcessoApagar | AcessoLerAtributos, FileShare.Read | FileShare.Delete, NaoSeguirLink);
        if (aberto.IsInvalid)
            return Marshal.GetLastPInvokeError() is ArquivoNaoEncontrado or CaminhoNaoEncontrado
                ? Remocao.JaNaoExiste
                : Remocao.Falhou;

        if (!Examinar(aberto, out var basica, out var padrao)) return Remocao.Falhou;

        const FileAttributes intocaveis = FileAttributes.ReparsePoint | FileAttributes.ReadOnly | FileAttributes.Directory;
        bool igualAoAnalisado = (basica.Atributos & intocaveis) == 0 &&
                                !Protecao.SoNaNuvem(basica.Atributos) &&
                                padrao.Tamanho == tamanho &&
                                DateTime.FromFileTimeUtc(basica.Escrita) == modificadoUtc &&
                                EstaEm(aberto, realEsperado);
        if (!igualAoAnalisado) return Remocao.Mantido;

        return MarcarParaSair(aberto) ? Remocao.Apagado : Remocao.Falhou;
    }

    /// <summary>Remove a pasta se ela estiver no caminho esperado, não for link e estiver vazia.</summary>
    public static bool PastaVazia(string caminho, string realEsperado)
    {
        using var aberta = Abrir(caminho, AcessoApagar | AcessoLerAtributos,
                                 FileShare.ReadWrite | FileShare.Delete, NaoSeguirLink | PermitirPasta);
        return !aberta.IsInvalid &&
               Examinar(aberta, out var basica, out _) &&
               (basica.Atributos & (FileAttributes.Directory | FileAttributes.ReparsePoint)) == FileAttributes.Directory &&
               EstaEm(aberta, realEsperado) &&
               MarcarParaSair(aberta);
    }

    private static SafeFileHandle Abrir(string caminho, uint acesso, FileShare compartilhar, uint opcoes) =>
        CreateFile(ComPrefixoLongo(caminho), acesso, compartilhar, 0, AbrirExistente, opcoes, 0);

    private static bool Examinar(SafeFileHandle h, out InformacaoBasica basica, out InformacaoPadrao padrao)
    {
        padrao = default;
        return LerBasica(h, InfoBasica, out basica, Marshal.SizeOf<InformacaoBasica>()) &&
               LerPadrao(h, InfoPadrao, out padrao, Marshal.SizeOf<InformacaoPadrao>());
    }

    private static bool MarcarParaSair(SafeFileHandle h)
    {
        var exclusao = new InformacaoDeExclusao { Apagar = 1 };
        return Gravar(h, InfoExclusao, in exclusao, Marshal.SizeOf<InformacaoDeExclusao>());
    }

    private static bool EstaEm(SafeFileHandle h, string esperado) =>
        CaminhoDe(h) is { } real &&
        Path.TrimEndingDirectorySeparator(real)
            .Equals(Path.TrimEndingDirectorySeparator(esperado), StringComparison.OrdinalIgnoreCase);

    private static string? CaminhoDe(SafeFileHandle h)
    {
        var texto = new char[512];
        int usados = CaminhoFinal(h, texto, texto.Length, 0);
        if (usados >= texto.Length)
        {
            texto = new char[usados + 1];
            usados = CaminhoFinal(h, texto, texto.Length, 0);
        }
        return usados > 0 && usados < texto.Length ? SemPrefixoLongo(new string(texto, 0, usados)) : null;
    }

    private const string PrefixoLongo = @"\\?\", PrefixoLongoDeRede = @"\\?\UNC\", PrefixoDeRede = @"\\";

    private static string ComPrefixoLongo(string c) =>
        c.StartsWith(PrefixoLongo, StringComparison.Ordinal) ? c
        : c.StartsWith(PrefixoDeRede, StringComparison.Ordinal) ? PrefixoLongoDeRede + c[PrefixoDeRede.Length..]
        : PrefixoLongo + c;

    private static string SemPrefixoLongo(string c) =>
        c.StartsWith(PrefixoLongoDeRede, StringComparison.Ordinal) ? PrefixoDeRede + c[PrefixoLongoDeRede.Length..]
        : c.StartsWith(PrefixoLongo, StringComparison.Ordinal) ? c[PrefixoLongo.Length..]
        : c;

    [StructLayout(LayoutKind.Sequential)]
    private struct InformacaoBasica
    {
        public long Criacao, Acesso, Escrita, Mudanca;
        public FileAttributes Atributos;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct InformacaoPadrao
    {
        public long Alocado, Tamanho;
        public uint Links;
        public byte ExclusaoPendente, EhPasta;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct InformacaoDeExclusao
    {
        public byte Apagar;
    }

    [DllImport("kernel32.dll", EntryPoint = "CreateFileW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFile(string nome, uint acesso, FileShare compartilhar, nint seguranca,
                                                    uint modo, uint opcoes, nint modelo);

    [DllImport("kernel32.dll", EntryPoint = "GetFileInformationByHandleEx", SetLastError = true)]
    private static extern bool LerBasica(SafeFileHandle h, int classe, out InformacaoBasica dados, int tamanho);

    [DllImport("kernel32.dll", EntryPoint = "GetFileInformationByHandleEx", SetLastError = true)]
    private static extern bool LerPadrao(SafeFileHandle h, int classe, out InformacaoPadrao dados, int tamanho);

    [DllImport("kernel32.dll", EntryPoint = "SetFileInformationByHandle", SetLastError = true)]
    private static extern bool Gravar(SafeFileHandle h, int classe, in InformacaoDeExclusao dados, int tamanho);

    [DllImport("kernel32.dll", EntryPoint = "GetFinalPathNameByHandleW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int CaminhoFinal(SafeFileHandle h, [Out] char[] caminho, int tamanho, uint opcoes);
}

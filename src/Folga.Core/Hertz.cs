using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace Folga.Core;

/// <summary>Programa do fabricante que muda a taxa do mouse (o Windows não tem como).</summary>
public sealed record MarcaDeMouse(string Vid, string Nome, string? Winget);

public static class Hertz
{
    private static readonly MarcaDeMouse[] Marcas =
    [
        new("046D", "Logitech", "Logitech.GHUB"), new("1532", "Razer", "RazerInc.RazerInstaller.Synapse4"),
        new("1038", "SteelSeries", "SteelSeries.GG"), new("1B1C", "Corsair", "Corsair.iCUE.5"),
    ];

    /// <summary>Marca pelo código USB (VID) no nome do dispositivo.</summary>
    public static MarcaDeMouse? Marca(string dispositivo)
    {
        var m = Regex.Match(dispositivo, "VID_([0-9A-Fa-f]{4})");
        if (!m.Success) return null;
        string vid = m.Groups[1].Value.ToUpperInvariant();
        return Marcas.FirstOrDefault(x => x.Vid == vid) ?? new MarcaDeMouse(vid, "marca não reconhecida", null);
    }

    /// <summary>Marcas dos mouses conectados.</summary>
    public static List<MarcaDeMouse> Mouses()
    {
        uint quantos = 0, tamanho = (uint)Marshal.SizeOf<Item>();
        GetRawInputDeviceList(null, ref quantos, tamanho);
        var itens = new Item[quantos];
        if (quantos == 0 || GetRawInputDeviceList(itens, ref quantos, tamanho) == uint.MaxValue) return [];
        var marcas = new List<MarcaDeMouse>();
        foreach (var item in itens.Where(i => i.Tipo == 0 /* mouse */))
        {
            var nome = new StringBuilder(512);
            uint n = 512;
            GetRawInputDeviceInfo(item.Aparelho, 0x20000007 /* nome */, nome, ref n);
            if (Marca(nome.ToString()) is { } marca) marcas.Add(marca);
        }
        return marcas.DistinctBy(m => m.Vid).ToList();
    }

    /// <summary>
    /// Muda os hertz da tela principal na resolução atual. gravar=false é temporário: <see cref="Restaurar"/> volta.
    /// </summary>
    public static bool Aplicar(int hertz, bool gravar, bool soTestar = false)
    {
        var modo = new Modo { Tamanho = (ushort)Marshal.SizeOf<Modo>() };
        if (!EnumDisplaySettings(null, -1, ref modo)) return false;
        modo.Frequencia = (uint)hertz;
        modo.Campos = 0x80000 | 0x100000 | 0x400000; // largura, altura, frequência
        uint opcoes = soTestar ? 2u : gravar ? 1u : 0u;
        return ChangeDisplaySettings(ref modo, opcoes) == 0;
    }

    /// <summary>Volta à configuração salva do Windows.</summary>
    public static void Restaurar() => ChangeDisplaySettings(0, 0);

    [StructLayout(LayoutKind.Sequential)]
    private struct Item { public IntPtr Aparelho; public uint Tipo; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct Modo
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Nome;
        public ushort VersaoSpec, VersaoDriver, Tamanho, Extra;
        public uint Campos;
        public int X, Y;
        public uint Orientacao, SaidaFixa;
        public short Cor, Duplex, ResolucaoY, Tt, Collate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Formulario;
        public ushort Pixels;
        public uint Bits, Largura, Altura, Opcoes, Frequencia, Icm, Intent, Midia, Dither, R1, R2, PanLargura, PanAltura;
    }

    [DllImport("user32.dll")] private static extern uint GetRawInputDeviceList([Out] Item[]? itens, ref uint quantos, uint tamanho);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern uint GetRawInputDeviceInfo(IntPtr aparelho, uint comando, StringBuilder dados, ref uint tamanho);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool EnumDisplaySettings(string? d, int modo, ref Modo dados);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "ChangeDisplaySettingsW")]
    private static extern int ChangeDisplaySettings(ref Modo dados, uint opcoes);
    [DllImport("user32.dll", EntryPoint = "ChangeDisplaySettingsW")] private static extern int ChangeDisplaySettings(nint nada, uint opcoes);
}

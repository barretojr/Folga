namespace Folga.Core;

/// <summary>Atalho global no formato "Ctrl+Alt+F9". Mods usa os valores do RegisterHotKey do Windows.</summary>
public readonly record struct Atalho(uint Mods, uint Tecla)
{
    public const uint Alt = 1, Ctrl = 2, Shift = 4, Win = 8;

    private static readonly Dictionary<string, uint> Teclas = CriarTeclas();

    private static Dictionary<string, uint> CriarTeclas()
    {
        var t = new Dictionary<string, uint>(StringComparer.OrdinalIgnoreCase);
        for (char c = 'A'; c <= 'Z'; c++) t[c.ToString()] = c;
        for (char c = '0'; c <= '9'; c++) t[c.ToString()] = c;
        for (uint i = 1; i <= 24; i++) t["F" + i] = 0x6F + i;
        for (uint i = 0; i <= 9; i++) t["Num" + i] = 0x60 + i;
        t["Espaço"] = 0x20; t["PageUp"] = 0x21; t["PageDown"] = 0x22; t["End"] = 0x23; t["Home"] = 0x24;
        t["Esquerda"] = 0x25; t["Cima"] = 0x26; t["Direita"] = 0x27; t["Baixo"] = 0x28;
        t["Insert"] = 0x2D; t["Delete"] = 0x2E; t["Pause"] = 0x13;
        return t;
    }

    public static bool Tentar(string? texto, out Atalho atalho)
    {
        atalho = default;
        uint mods = 0, tecla = 0;
        foreach (var parte in (texto ?? "").Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            switch (parte.ToLowerInvariant())
            {
                case "ctrl": mods |= Ctrl; break;
                case "alt": mods |= Alt; break;
                case "shift": mods |= Shift; break;
                case "win": mods |= Win; break;
                default:
                    if (tecla != 0 || !Teclas.TryGetValue(parte, out tecla)) return false;
                    break;
            }
        }
        // Sem Ctrl, Alt ou Win, o atalho "roubaria" a digitação normal.
        if (tecla == 0 || (mods & (Ctrl | Alt | Win)) == 0) return false;
        atalho = new Atalho(mods, tecla);
        return true;
    }

    public override string ToString()
    {
        var partes = new List<string>(4);
        if ((Mods & Ctrl) != 0) partes.Add("Ctrl");
        if ((Mods & Alt) != 0) partes.Add("Alt");
        if ((Mods & Shift) != 0) partes.Add("Shift");
        if ((Mods & Win) != 0) partes.Add("Win");
        uint tecla = Tecla;
        partes.Add(Teclas.FirstOrDefault(t => t.Value == tecla).Key ?? "?");
        return string.Join("+", partes);
    }
}

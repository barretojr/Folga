using System.Runtime.InteropServices;
using System.Windows.Interop;
using Folga.Core;

namespace Folga;

/// <summary>Atalhos que funcionam em qualquer lugar do Windows, mesmo com a janela fechada.</summary>
public sealed class Atalhos : IDisposable
{
    private readonly HwndSource _janela;
    private readonly Dictionary<int, Action> _acoes = [];
    private int _proximo = 1;

    public Atalhos()
    {
        _janela = new HwndSource(new HwndSourceParameters("FolgaAtalhos") { ParentWindow = new IntPtr(-3) /* só mensagens */ });
        _janela.AddHook(Mensagem);
    }

    /// <summary>false quando o texto é inválido ou outro programa já usa o atalho.</summary>
    public bool Registrar(string texto, Action acao)
    {
        if (!Atalho.Tentar(texto, out var a)) return false;
        int id = _proximo++;
        if (!RegisterHotKey(_janela.Handle, id, a.Mods | 0x4000 /* sem repetir */, a.Tecla)) return false;
        _acoes[id] = acao;
        return true;
    }

    public void Limpar()
    {
        foreach (var id in _acoes.Keys) UnregisterHotKey(_janela.Handle, id);
        _acoes.Clear();
    }

    private IntPtr Mensagem(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool tratada)
    {
        if (msg == 0x0312 /* WM_HOTKEY */ && _acoes.TryGetValue(w.ToInt32(), out var acao))
        {
            tratada = true;
            _janela.Dispatcher.BeginInvoke(acao);
        }
        return IntPtr.Zero;
    }

    public void Dispose()
    {
        Limpar();
        _janela.Dispose();
    }

    [DllImport("user32.dll")] private static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint tecla);
    [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr h, int id);
}

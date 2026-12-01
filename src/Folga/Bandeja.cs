using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Folga.Core;

namespace Folga;

/// <summary>Ícone na bandeja com a porcentagem de RAM em uso.</summary>
public sealed class Bandeja : IDisposable
{
    private readonly NotifyIcon _icone = new() { Visible = false, Text = "Folga" };
    private Icon? _desenho;
    private (int, int) _ultimo = (-1, -1);
    private readonly ToolStripMenuItem _atualizar = new() { Visible = false };
    private string? _novidade;

    public Bandeja(Action abrir, Action fecharGrupo, Action sair, Action atualizar)
    {
        var menu = new ContextMenuStrip();
        _atualizar.Click += (_, _) => atualizar();
        menu.Items.Add(_atualizar);
        menu.Items.Add("Abrir o Folga", null, (_, _) => abrir());
        menu.Items.Add("Fechar o grupo agora", null, (_, _) => fecharGrupo());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Sair", null, (_, _) => sair());
        _icone.ContextMenuStrip = menu;
        _icone.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) abrir(); };
        _icone.BalloonTipClicked += (_, _) => abrir();
    }

    public void Atualizar(Memoria m)
    {
        int uso = (int)Math.Round(m.FracaoUso * 100);
        int reservada = (int)Math.Round(m.FracaoReservada * 100);
        _icone.Text = $"Folga · RAM {Formato.Bytes(m.EmUso)} de {Formato.Bytes(m.Total)}\n" +
                      $"Reservada {Formato.Bytes(m.Reservada)} de {Formato.Bytes(m.LimiteReservada)}";
        if (_novidade != null) _icone.Text = $"Folga {_novidade} disponível · RAM {uso}%";
        if (_ultimo != (uso, reservada))
        {
            _ultimo = (uso, reservada);
            var anterior = _desenho;
            _desenho = Desenhar(uso, Math.Max(uso, reservada));
            _icone.Icon = _desenho;
            anterior?.Dispose();
        }
        _icone.Visible = true;
    }

    public void MostrarNovidade(string? versao)
    {
        _novidade = versao;
        _atualizar.Text = $"Atualizar para {versao}";
        _atualizar.Visible = versao != null;
    }

    public void Avisar(string titulo, string texto) =>
        _icone.ShowBalloonTip(6000, titulo, texto, ToolTipIcon.None);

    private static Icon Desenhar(int numero, int pior)
    {
        using var bmp = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            var fundo = pior >= 90 ? Color.FromArgb(200, 40, 40)
                      : pior >= 75 ? Color.FromArgb(190, 120, 0)
                      : Color.FromArgb(30, 30, 30);
            using var pincel = new SolidBrush(fundo);
            g.FillRectangle(pincel, 0, 0, 32, 32);
            using var fonte = new Font("Segoe UI", numero >= 100 ? 14 : 19, FontStyle.Bold, GraphicsUnit.Pixel);
            using var centro = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            g.DrawString(numero.ToString(), fonte, Brushes.White, new RectangleF(-2, 0, 36, 32), centro);
        }
        IntPtr h = bmp.GetHicon();
        try
        {
            using var temporario = Icon.FromHandle(h);
            return (Icon)temporario.Clone();
        }
        finally { DestroyIcon(h); }
    }

    public void Dispose()
    {
        _icone.Visible = false;
        _icone.ContextMenuStrip?.Dispose();
        _icone.Dispose();
        _desenho?.Dispose();
    }

    [DllImport("user32.dll")] private static extern bool DestroyIcon(IntPtr h);
}

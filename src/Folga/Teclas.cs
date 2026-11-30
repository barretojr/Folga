using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using Folga.Core;

namespace Folga;

/// <summary>Desenha a imagem de cada tecla do Ulanzi Deck: anel de progresso, valor e rótulo.</summary>
public static partial class Teclas
{
    public static readonly string[] Tipos =
    [
        "cpu-temp", "cpu-uso", "cpu-watts", "cpu-mhz", "gpu-temp", "gpu-uso", "gpu-watts", "gpu-mhz", "vram",
        "ram", "reservada", "fan", "rede", "disco-temp", "fps", "discos", "limpar", "grupo", "painel",
    ];

    public static string? Desenhar(string tipo, App app)
    {
        // "discos:2" pede a página de um disco específico.
        var partes = tipo.Split(':', 2);
        tipo = partes[0];
        // Teclas de navegação do "Painel Folga".
        if (tipo == "voltar") return Imagem("PAINEL", "‹", "voltar", null, Color.FromArgb(116, 217, 159));
        if (tipo == "mais") return Imagem("PAINEL", "›", "mais", null, Color.FromArgb(116, 217, 159));
        if (tipo == "vazio") return Vazia();
        if (tipo == "disco") return partes.Length > 1 && int.TryParse(partes[1], out int n) && n >= 1 && n <= Discos().Count ? DesenharDiscos(n) : Vazia();
        if (!Tipos.Contains(tipo)) return null;
        if (tipo == "discos") return DesenharDiscos(partes.Length > 1 && int.TryParse(partes[1], out int p) ? p : 0);
        if (tipo == "limpar") return Imagem("LIMPEZA", "LIMPAR", "rápida", null, Color.FromArgb(116, 217, 159));
        if (tipo == "grupo") return Imagem("GRUPO", "FECHAR", "", null, Color.FromArgb(232, 104, 90));
        if (tipo == "painel") return Imagem("FOLGA", "ABRIR", "", null, Color.FromArgb(116, 217, 159));
        if (tipo is "ram" or "reservada")
        {
            var m = Memoria.Ler();
            var (f, usado) = tipo == "ram" ? (m.FracaoUso, m.EmUso) : (m.FracaoReservada, m.Reservada);
            return Imagem(tipo == "ram" ? "RAM" : "RESERV.", $"{f * 100:0}%", Formato.Bytes(usado), f, CorDe(f));
        }
        if (tipo == "fps")
        {
            var q = app.Quadros.PrimeiroPlano();
            return Imagem("FPS", q == null ? "--" : $"{q.Atual:0}", q == null ? (Environment.IsPrivilegedProcess ? "sem jogo" : "só admin") : $"1% {q.Baixo1:0}",
                          null, Color.FromArgb(116, 217, 159));
        }

        var r = app.Sensores.Ler().Resumo;
        string Tela(float? v, string unidade) => v is { } x ? $"{x:0}{unidade}" : "--";
        (string, string, string, double?) d = tipo switch
        {
            "cpu-temp" => ("CPU", Tela(r.CpuTemp, "°"), r.CpuTemp == null ? "só admin" : "temp.", r.CpuTemp / 100.0),
            "cpu-uso" => ("CPU", Tela(r.CpuUso, "%"), "uso", r.CpuUso / 100.0),
            "cpu-watts" => ("CPU", Tela(r.CpuWatts, "W"), "consumo", r.CpuWatts / 150.0),
            "cpu-mhz" => ("CPU", Tela(r.CpuMhz, ""), "MHz", r.CpuMhz / 6000.0),
            "gpu-temp" => ("GPU", Tela(r.GpuTemp, "°"), "temp.", r.GpuTemp / 100.0),
            "gpu-uso" => ("GPU", Tela(r.GpuUso, "%"), "uso", r.GpuUso / 100.0),
            "gpu-watts" => ("GPU", Tela(r.GpuWatts, "W"), "consumo", r.GpuWatts / 250.0),
            "gpu-mhz" => ("GPU", Tela(r.GpuMhz, ""), "MHz", r.GpuMhz / 3000.0),
            "vram" => ("VRAM", r.VramUsadaMb is { } u ? $"{u / 1024:0.0}" : "--", "GB", r.VramUsadaMb / (double?)r.VramTotalMb),
            "fan" => ("FAN", Tela(r.FanRpm, ""), "RPM", r.FanRpm / 3000.0),
            "rede" => ("REDE", $"↓{(r.RedeDesce ?? 0) / 1048576:0.0}", $"↑{(r.RedeSobe ?? 0) / 1048576:0.0} MB/s", null),
            _ => ("DISCO", Tela(r.DiscoTemp, "°"), "temp.", r.DiscoTemp / 80.0),
        };
        return Imagem(d.Item1, d.Item2, d.Item3, d.Item4, CorDe(d.Item4 ?? 0.3));
    }

    private static Color CorDe(double f) =>
        f >= 0.88 ? Color.FromArgb(232, 104, 90) : f >= 0.72 ? Color.FromArgb(229, 165, 68) : Color.FromArgb(116, 217, 159);

    private static string Imagem(string rotulo, string valor, string rodape, double? fracao, Color cor)
    {
        const int T = 196;
        return Quadro(g =>
        {
            using var trilha = new Pen(Color.FromArgb(38, 43, 41), 13) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            using var arco = new Pen(cor, 13) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            var area = new RectangleF(13, 13, T - 26, T - 26);
            g.DrawArc(trilha, area, 135, 270);
            // Sem leitura ("--") o anel fica vazio.
            float angulo = valor == "--" ? 0 : (float)(270 * Math.Clamp(fracao ?? 1, 0, 1));
            if (angulo > 1) g.DrawArc(arco, area, 135, angulo);

            using var centro = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap };
            void Texto(string t, float tamanho, Color c, float y, FontStyle estilo)
            {
                using var fonte = new Font("Segoe UI", tamanho, estilo, GraphicsUnit.Pixel);
                using var pincel = new SolidBrush(c);
                g.DrawString(t, fonte, pincel, new RectangleF(0, y - 30, T, 60), centro);
            }
            Texto(rotulo, 24, Color.FromArgb(150, 160, 154), 56, FontStyle.Bold);
            Texto(valor, valor.Length > 5 ? 34 : valor.Length > 3 ? 44 : 54, Color.White, 102, FontStyle.Bold);
            Texto(rodape, 21, Color.FromArgb(150, 160, 154), 148, FontStyle.Regular);
        });
    }

    private static string Vazia() => Quadro(_ => { });

    private static string Quadro(Action<Graphics> desenhar)
    {
        using var bmp = new Bitmap(196, 196);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            g.Clear(Color.FromArgb(15, 17, 16));
            desenhar(g);
        }
        using var memoria = new MemoryStream();
        bmp.Save(memoria, ImageFormat.Png);
        return "data:image/png;base64," + Convert.ToBase64String(memoria.ToArray());
    }
}

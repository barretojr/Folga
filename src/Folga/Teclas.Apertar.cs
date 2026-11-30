using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using Folga.Core;

namespace Folga;

/// <summary>Imagem devolvida ao apertar e por quantos segundos ela fica na tecla.</summary>
public sealed record Aperto(string png, int segundos);

public static partial class Teclas
{
    private static readonly Dictionary<string, DateTime> Pedidos = [];
    private static bool _ocupado;

    private static List<DriveInfo> Discos() =>
        DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed && d.IsReady).ToList();

    /// <summary>pagina 0 = todos os discos numa tecla; 1..n = um disco.</summary>
    private static string DesenharDiscos(int pagina)
    {
        var discos = Discos();
        double Uso(DriveInfo d) => 1 - (double)d.TotalFreeSpace / d.TotalSize;
        if (pagina >= 1 && pagina <= discos.Count)
        {
            var d = discos[pagina - 1];
            return Imagem("DISCO " + d.Name.TrimEnd('\\'), $"{Uso(d) * 100:0}%", $"{Formato.Bytes(d.TotalFreeSpace)} livres", Uso(d), CorDe(Uso(d)));
        }
        return Quadro(g =>
        {
            int n = Math.Min(discos.Count, 4);
            float altura = 170f / Math.Max(1, n);
            for (int i = 0; i < n; i++)
            {
                var d = discos[i];
                float y = 14 + i * altura;
                using var fonte = new Font("Segoe UI", n > 3 ? 20 : 24, FontStyle.Bold, GraphicsUnit.Pixel);
                using var claro = new SolidBrush(Color.White);
                using var direita = new StringFormat { Alignment = StringAlignment.Far };
                g.DrawString(d.Name.TrimEnd('\\'), fonte, claro, 14, y);
                g.DrawString($"{Uso(d) * 100:0}%", fonte, claro, new RectangleF(60, y, 122, 34), direita);
                using var trilha = new SolidBrush(Color.FromArgb(35, 42, 63));
                using var cheio = new SolidBrush(CorDe(Uso(d)));
                float barra = y + (n > 3 ? 28 : 36);
                g.FillRectangle(trilha, 18, barra, 160, 9);
                g.FillRectangle(cheio, 18, barra, (float)(160 * Uso(d)), 9);
            }
        });
    }

    /// <summary>
    /// RAM e Limpar pedem um segundo aperto em até 5 s: um toque sem querer não fecha nem apaga nada.
    /// As demais teclas abrem o painel do Folga.
    /// </summary>
    public static async Task<Aperto?> Apertar(string tipo, App app)
    {
        if (!Tipos.Contains(tipo)) return null;
        if (tipo is not ("ram" or "reservada" or "grupo" or "limpar"))
        {
            await app.Dispatcher.InvokeAsync(app.MostrarPainel);
            return new Aperto(Desenhar(tipo, app)!, 0);
        }

        var vermelho = Color.FromArgb(244, 91, 105);
        var verde = Color.FromArgb(80, 220, 160);
        lock (Pedidos)
        {
            if (_ocupado) return new Aperto(Imagem("AGUARDE", "…", "", null, verde), 3);
            if (!Pedidos.TryGetValue(tipo, out var quando) || DateTime.UtcNow - quando > TimeSpan.FromSeconds(5))
            {
                Pedidos[tipo] = DateTime.UtcNow;
                return new Aperto(Imagem(tipo == "limpar" ? "LIMPAR?" : "FECHAR?", "DE NOVO", "para confirmar", null, vermelho), 5);
            }
            Pedidos.Remove(tipo);
            _ocupado = true;
        }
        try
        {
            if (tipo == "limpar")
            {
                long bytes = await Task.Run(LimpezaSuperficial);
                return new Aperto(Imagem("LIMPO", Formato.Bytes(bytes), "liberados", null, verde), 8);
            }
            long antes = Memoria.Ler().Disponivel;
            await await app.Dispatcher.InvokeAsync(() => app.FecharGrupoAsync(avisar: true));
            long ganho = Math.Max(0, Memoria.Ler().Disponivel - antes);
            return new Aperto(Imagem("RAM", "+" + Formato.Bytes(ganho), "disponível", null, verde), 8);
        }
        finally { lock (Pedidos) _ocupado = false; }
    }

    /// <summary>Só o que já vem marcado na tela de Limpeza: regras seguras, pulando apps abertos.</summary>
    private static long LimpezaSuperficial()
    {
        var limpador = new Limpador(Pastas.Atuais());
        long bytes = 0;
        foreach (var regra in LeitorDeRegras.Embutidas().Regras.Where(r => r.MarcadaPorPadrao))
        {
            var achado = limpador.Analisar(regra);
            if (achado.Arquivos.Count == 0 || achado.Abertos.Length > 0) continue;
            var r = limpador.Limpar(achado);
            Historico.Anotar(r);
            bytes += r.Bytes;
        }
        return bytes;
    }
}

using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using Folga.Core;

namespace Folga;

/// <summary>Imagem devolvida ao apertar e por quantos segundos ela fica na tecla.</summary>
public sealed record Aperto(string png, int segundos);

/// <summary>Tecla de um app aberto; alvo é a chave que o aperto devolve, para fechar o mesmo app que aparecia.</summary>
public sealed record TeclaDeApp(string png, string? alvo);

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
                using var trilha = new SolidBrush(Color.FromArgb(38, 43, 41));
                using var cheio = new SolidBrush(CorDe(Uso(d)));
                float barra = y + (n > 3 ? 28 : 36);
                g.FillRectangle(trilha, 18, barra, 160, 9);
                g.FillRectangle(cheio, 18, barra, (float)(160 * Uso(d)), 9);
            }
        });
    }

    private static (DateTime Quando, List<AppAberto> Apps) _abertos;

    private static List<AppAberto> Abertos()
    {
        lock (Pedidos)
        {
            if (DateTime.UtcNow - _abertos.Quando > TimeSpan.FromSeconds(1.5)) _abertos = (DateTime.UtcNow, Agrupador.Agrupar().Apps);
            return _abertos.Apps;
        }
    }

    private static string Curto(string nome) => nome.Length > 12 ? nome[..11] + "…" : nome;

    /// <summary>O app que está na posição n (a partir de 1) entre os que mais usam RAM.</summary>
    public static TeclaDeApp DesenharApp(int n)
    {
        var apps = Abertos();
        if (n < 1 || n > apps.Count) return new TeclaDeApp(Vazia(), null);
        var a = apps[n - 1];
        return new TeclaDeApp(Imagem(Curto(a.Nome), Formato.Bytes(a.Privada), "fechar",
                                     (double)a.Privada / Math.Max(1, apps[0].Privada), Color.FromArgb(116, 217, 159)), a.Chave);
    }

    /// <summary>
    /// RAM e Limpar pedem um segundo aperto em até 5 s: um toque sem querer não fecha nem apaga nada.
    /// As demais teclas abrem o painel do Folga.
    /// </summary>
    public static async Task<Aperto?> Apertar(string tipo, App app)
    {
        AppAberto? alvo = null;
        if (tipo.StartsWith("fechar:", StringComparison.Ordinal))
        {
            string chave = tipo["fechar:".Length..];
            alvo = (await Task.Run(Agrupador.Agrupar)).Apps.FirstOrDefault(x => x.Chave.Equals(chave, StringComparison.OrdinalIgnoreCase));
            if (alvo == null) return new Aperto(Imagem("APP", "já", "fechado", null, Color.FromArgb(116, 217, 159)), 3);
        }
        else if (!Tipos.Contains(tipo)) return null;
        else if (tipo is not ("ram" or "reservada" or "grupo" or "limpar" or "rede-testar"))
        {
            await app.Dispatcher.InvokeAsync(app.MostrarPainel);
            return new Aperto(Desenhar(tipo, app)!, 0);
        }

        var vermelho = Color.FromArgb(232, 104, 90);
        var verde = Color.FromArgb(116, 217, 159);
        lock (Pedidos)
        {
            if (_ocupado) return new Aperto(Imagem("AGUARDE", "…", "", null, verde), 3);
            if (!Pedidos.TryGetValue(tipo, out var quando) || DateTime.UtcNow - quando > TimeSpan.FromSeconds(5))
            {
                Pedidos[tipo] = DateTime.UtcNow;
                string pergunta = alvo != null ? Curto(alvo.Nome) : tipo == "limpar" ? "LIMPAR?" : tipo == "rede-testar" ? "TESTAR?" : "FECHAR?";
                return new Aperto(Imagem(pergunta, "DE NOVO", alvo != null ? "para fechar" : "para confirmar", null, vermelho), 5);
            }
            Pedidos.Remove(tipo);
            _ocupado = true;
        }
        try
        {
            if (alvo != null)
            {
                // Como o botão Fechar do painel: app comum só recebe o pedido, como no X da janela.
                var modo = alvo.Loja != null ? Forcar.Sempre : Forcar.Nunca;
                var r = await Task.Run(() => Fechador.FecharAsync(alvo, modo, TimeSpan.FromSeconds(6)));
                bool fechou = r.Desfecho == Desfecho.Fechado;
                lock (Pedidos) _abertos = default;
                return new Aperto(Imagem(Curto(alvo.Nome), fechou ? "OK" : "ABERTO", fechou ? "fechado" : "veja o PC",
                                         null, fechou ? verde : vermelho), 6);
            }
            if (tipo == "rede-testar")
            {
                _ = app.Dispatcher.InvokeAsync(() => app.TestarRedeAsync());
                return new Aperto(Imagem("REDE", "…", "testando", null, verde), 5);
            }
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

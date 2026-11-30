using System.Net;
using System.Text.Json;
using Folga.Core;
using Microsoft.Win32;

namespace Folga.Tests;

public class NovidadesTests
{
    [Fact]
    public void OtimizacaoVoltaExatamenteAoQueEra()
    {
        using var c = new Caixa();
        string chave = @"Software\FolgaTeste\" + Guid.NewGuid().ToString("N");
        try
        {
            using (var k = Registry.CurrentUser.CreateSubKey(chave)) k.SetValue("existia", 7, RegistryValueKind.DWord);
            var o = new Otimizacao("teste", "t", "t", "t", new Valor(chave, "existia", 0), new Valor(chave, "nova", "x"));
            var otimizador = new Otimizador(Path.Combine(c.Raiz, "copia.json"));

            Assert.False(otimizador.Ligada(o));
            otimizador.Aplicar(o);
            otimizador.Aplicar(o); // aplicar de novo não pode sobrescrever a cópia original
            Assert.True(otimizador.Ligada(o));

            Assert.True(otimizador.Desfazer(o));
            using var depois = Registry.CurrentUser.OpenSubKey(chave)!;
            Assert.Equal(7, depois.GetValue("existia"));
            Assert.Null(depois.GetValue("nova"));
            Assert.False(otimizador.Desfazer(o));
        }
        finally { Registry.CurrentUser.DeleteSubKeyTree(@"Software\FolgaTeste", throwOnMissingSubKey: false); }
    }

    [Fact]
    public void NenhumaOtimizacaoMexeEmSegurancaEDebloatSoRemoveDaLista()
    {
        var caminhos = Otimizador.Todas.SelectMany(o => o.Valores).Select(v => v.Caminho + "\\" + v.Nome);
        Assert.DoesNotContain(caminhos, c => new[] { "Defender", "EnableLUA", "WindowsUpdate", "Firewall", "DeviceGuard" }
            .Any(p => c.Contains(p, StringComparison.OrdinalIgnoreCase)));
        Assert.Equal(Otimizador.Todas.Length, Otimizador.Todas.Select(o => o.Id).Distinct().Count());
        Assert.False(Debloat.Remover(new AppDeFabrica("Microsoft.WindowsStore", "Loja")));
    }

    [Fact]
    public void LeValoresDoVdfDaSteam()
    {
        const string vdf = "\"libraryfolders\"\n{\n \"0\" { \"path\"  \"D:\\\\Jogos\\\\Steam\" }\n}";
        Assert.Equal([@"D:\Jogos\Steam"], Jogos.ValoresVdf(vdf, "path"));
    }

    [Fact]
    public async Task ServidorDoDeckExigeASenha()
    {
        using var c = new Caixa();
        string arquivo = Path.Combine(c.Raiz, "api.json");
        int chamadas = 0;
        using var api = new ApiLocal((m, p, v) => { chamadas++; return Task.FromResult<string?>(p == "/tecla" ? $"{{\"v\":\"{v}\"}}" : null); },
                                     arquivo, porta: 0);
        var senha = JsonDocument.Parse(File.ReadAllText(arquivo)).RootElement.GetProperty("senha").GetString()!;
        using var http = new HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{api.Porta}") };

        Assert.Equal(HttpStatusCode.Forbidden, (await http.GetAsync("/tecla?v=a")).StatusCode);
        http.DefaultRequestHeaders.Add("X-Folga", "errada");
        Assert.Equal(HttpStatusCode.Forbidden, (await http.PostAsync("/grupo", null)).StatusCode);
        Assert.Equal(0, chamadas);

        http.DefaultRequestHeaders.Remove("X-Folga");
        http.DefaultRequestHeaders.Add("X-Folga", senha);
        Assert.Equal("{\"v\":\"cpu-temp\"}", await http.GetStringAsync("/tecla?v=cpu-temp"));
        Assert.Equal(HttpStatusCode.NotFound, (await http.GetAsync("/nada")).StatusCode);
    }
}

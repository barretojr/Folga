using System.Text;
using Folga.Core;
using Microsoft.Win32;

namespace Folga.Tests;

public class MeuPcTests
{
    [Fact]
    public void LeOsPentesDaTabelaDoFirmwareEIgnoraEncaixeVazio()
    {
        static byte[] Pente(int megas, int mhz, string textos)
        {
            var parte = new byte[0x22];
            (parte[0], parte[1]) = (17, 0x22);
            (parte[0x0C], parte[0x0D]) = ((byte)megas, (byte)(megas >> 8));
            (parte[0x10], parte[0x17], parte[0x1A]) = (1, 2, 3);
            (parte[0x20], parte[0x21]) = ((byte)mhz, (byte)(mhz >> 8));
            return [.. parte, .. Encoding.ASCII.GetBytes(textos), 0];
        }
        byte[] tabela = [.. Pente(8192, 3600, "DIMM_A2\0A-DATA\0AX4U36\0"), .. Pente(0, 0, "DIMM_A1\0x\0y\0"), 127, 4, 0, 0, 0, 0];

        var pente = Assert.Single(MeuPc.LerPentes(tabela));

        Assert.Equal(new Pente("DIMM_A2", "A-DATA", "AX4U36", 8L << 30, 3600), pente);
    }

    [Fact]
    public void LeOsDiscosDoMaiorParaOMenor()
    {
        var discos = MeuPc.LerDiscos("""[{"N":"WD 240","T":"SSD","B":240000000000,"L":"NVMe"},{"N":"WD 4TB","T":"HDD","B":4000000000000,"L":"SATA"}]""");

        Assert.Equal(["HDD", "SSD NVMe"], discos.Select(d => d.Tipo));
        Assert.Single(MeuPc.LerDiscos("""{"N":"Um só","T":"Unspecified","B":1,"L":"SATA"}"""));
    }

    /// <summary>Roda o comando de verdade: um erro de aspas aqui só aparecia como lista vazia.</summary>
    [Fact]
    public void ListaOsDiscosDestaMaquina() => Assert.NotEmpty(MeuPc.Discos());

    [Fact]
    public void LeOsMonitoresDestaMaquina()
    {
        // No servidor de build pode não haver tela: só confere o que existir.
        Assert.All(MeuPc.Monitores(), t => Assert.True(t.Largura > 0 && t.HertzMaximo >= t.Hertz));
    }

    [Fact]
    public void ReconheceAjustaERestauraUmJogoUnityPeloRegistro()
    {
        // Uma empresa inventada: nenhum jogo de verdade é tocado.
        string empresa = "FolgaTeste_" + Guid.NewGuid().ToString("N"), chave = $@"Software\{empresa}\Jogo";
        using var caixa = new Caixa();
        string pasta = Path.Combine(caixa.Pastas.Temp, "Jogo");
        Directory.CreateDirectory(Path.Combine(pasta, "Jogo_Data"));
        File.WriteAllText(Path.Combine(pasta, "Jogo_Data", "app.info"), empresa + "\nJogo");
        var jogo = new Jogo("Steam", "Nome qualquer", pasta, null);
        try
        {
            using (var k = Registry.CurrentUser.CreateSubKey(chave))
            {
                k.SetValue("ShadowQuality_h2692908302", 2, RegistryValueKind.DWord);
                k.SetValue("GraphicsQualityMode_h1143830910", 100, RegistryValueKind.DWord);
            }
            // Só uma opção em comum não basta para presumir o que os valores significam.
            Assert.Null(AjusteDeJogo.Localizar(jogo, caixa.Pastas.Temp, caixa.Pastas.Temp));

            using (var k = Registry.CurrentUser.CreateSubKey(chave))
            {
                k.SetValue("ClutterQuality_h1", 0, RegistryValueKind.DWord);
                k.SetValue("PointLightShadows_h2", 0, RegistryValueKind.DWord);
                k.SetValue("DistantShadows_h3", 0, RegistryValueKind.DWord);
                k.SetValue("DOF_h193444936", 1, RegistryValueKind.DWord);
            }
            var achado = AjusteDeJogo.Localizar(jogo, caixa.Pastas.Temp, caixa.Pastas.Temp)!;
            Assert.Equal((MotorDeJogo.Unity, chave), (achado.Motor, achado.Arquivo));
            var ajuste = new AjusteDeJogo(chave, MotorDeJogo.Unity, Path.Combine(caixa.Pastas.Temp, "copias"));

            Assert.Equal(2, ajuste.Aplicar(0));
            using (var k = Registry.CurrentUser.OpenSubKey(chave)!)
            {
                Assert.Equal(0, k.GetValue("ShadowQuality_h2692908302"));
                Assert.Equal(100, k.GetValue("GraphicsQualityMode_h1143830910")); // o que não é opção gráfica fica
            }
            ajuste.Desfazer();
            using (var k = Registry.CurrentUser.OpenSubKey(chave)!)
                Assert.Equal((2, 1), ((int)k.GetValue("ShadowQuality_h2692908302")!, (int)k.GetValue("DOF_h193444936")!));
        }
        finally { Registry.CurrentUser.DeleteSubKeyTree($@"Software\{empresa}", throwOnMissingSubKey: false); }
    }
}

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
    public void AjustaERestauraOValheimNoRegistro()
    {
        // Uma chave descartável no lugar da do jogo: o Valheim de verdade não é tocado.
        string chave = @"Software\FolgaTeste_" + Guid.NewGuid().ToString("N");
        using var caixa = new Caixa();
        try
        {
            using (var k = Registry.CurrentUser.CreateSubKey(chave))
            {
                k.SetValue("ShadowQuality_h2692908302", 2, RegistryValueKind.DWord);
                k.SetValue("DOF_h193444936", 1, RegistryValueKind.DWord);
                k.SetValue("GraphicsQualityMode_h1143830910", 100, RegistryValueKind.DWord);
            }
            var ajuste = new AjusteDeJogo(chave, MotorDeJogo.Valheim, Path.Combine(caixa.Pastas.Temp, "copias"));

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
        finally { Registry.CurrentUser.DeleteSubKeyTree(chave, throwOnMissingSubKey: false); }
    }
}
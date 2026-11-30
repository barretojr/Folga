using Folga.Core;
using Microsoft.Win32;

namespace Folga.Tests;

public class InicializacaoTests
{
    [Fact]
    public void ListaDesligaELigaSemApagarAEntrada()
    {
        // Chaves descartáveis no lugar das do Windows: nada do PC é tocado.
        string raiz = @"Software\FolgaTeste_" + Guid.NewGuid().ToString("N");
        var lista = new ListaNoRegistro(RegistryHive.CurrentUser, RegistryView.Registry64, raiz + @"\Run", raiz + @"\Marcas", "Teste");
        using var caixa = new Caixa();
        string pasta = Path.Combine(caixa.Pastas.Temp, "inicializar");
        Directory.CreateDirectory(pasta);
        File.WriteAllText(Path.Combine(pasta, "atalho.lnk"), "");
        File.WriteAllText(Path.Combine(pasta, "desktop.ini"), "");
        try
        {
            using (var k = Registry.CurrentUser.CreateSubKey(lista.Programas)) k.SetValue("MeuApp", "\"C:\\x y\\app.exe\" -tray");
            List<ItemInicializacao> Ler() => Inicializacao.Listar([lista], [new PastaDeInicio(pasta, RegistryHive.CurrentUser, raiz + @"\Pasta")]);

            Assert.Equal(["atalho", "MeuApp"], Ler().Select(i => i.Nome).Order(StringComparer.OrdinalIgnoreCase));
            Assert.All(Ler(), i => Assert.True(i.Ativo && !i.TodosUsuarios));

            Inicializacao.Definir(Ler().Single(i => i.Nome == "MeuApp"), false);
            Inicializacao.Definir(Ler().Single(i => i.Nome == "atalho"), false);
            Assert.All(Ler(), i => Assert.False(i.Ativo));
            using (var k = Registry.CurrentUser.OpenSubKey(lista.Programas)!) Assert.NotNull(k.GetValue("MeuApp"));
            using (var k = Registry.CurrentUser.OpenSubKey(raiz + @"\Marcas")!)
            {
                var marca = (byte[])k.GetValue("MeuApp")!;
                Assert.Equal((12, 3), (marca.Length, (int)marca[0]));
            }

            Inicializacao.Definir(Ler().Single(i => i.Nome == "MeuApp"), true);
            Assert.True(Ler().Single(i => i.Nome == "MeuApp").Ativo);
        }
        finally { Registry.CurrentUser.DeleteSubKeyTree(raiz, throwOnMissingSubKey: false); }
    }

    [Theory]
    [InlineData("rundll32 algo.dll,Entrada", "rundll32")]
    [InlineData("\"sem fim", "sem fim")]
    public void ExtraiOExecutavelEmCasosSemExtensaoOuSemAspaFinal(string linha, string esperado) =>
        Assert.Equal(esperado, Inicializacao.Executavel(linha));
}
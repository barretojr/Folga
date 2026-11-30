using Folga.Core;

namespace Folga.Tests;

public class AjusteDeJogoTests
{
    private const string Lol = "[General]\r\nWindowMode=2\r\nWaitForVerticalSync=1\r\n[Performance]\r\nShadowQuality=2\r\n" +
                               "FrameCapType=2\r\nCharacterQuality=2\r\nEnableFXAA=1\r\n";

    private static (Caixa Caixa, string Arquivo, AjusteDeJogo Ajuste) Montar(string conteudo, MotorDeJogo motor)
    {
        var caixa = new Caixa();
        Directory.CreateDirectory(caixa.Pastas.Temp);
        string arquivo = Path.Combine(caixa.Pastas.Temp, "opcoes.ini");
        File.WriteAllText(arquivo, conteudo);
        return (caixa, arquivo, new AjusteDeJogo(arquivo, motor, Path.Combine(caixa.Pastas.Temp, "copias")));
    }

    [Fact]
    public void MudaSoAsOpcoesGraficasEDesfazIgual()
    {
        var (caixa, arquivo, ajuste) = Montar(Lol, MotorDeJogo.LeagueOfLegends);
        using var _ = caixa;
        Assert.Equal("Média", ajuste.Comparar(4).Single(o => o.Chave == "CharacterQuality").AtualTexto);

        Assert.True(ajuste.Aplicar(0) > 0);
        Assert.Equal(Lol.Replace("VerticalSync=1", "VerticalSync=0").Replace("ShadowQuality=2", "ShadowQuality=0")
                        .Replace("CharacterQuality=2", "CharacterQuality=0").Replace("FXAA=1", "FXAA=0"), File.ReadAllText(arquivo));

        // Aplicar de novo não pode trocar o "original" guardado.
        ajuste.Aplicar(4);
        ajuste.Desfazer();
        Assert.Equal(Lol, File.ReadAllText(arquivo));
        Assert.False(ajuste.PodeDesfazer);
    }

    [Fact]
    public void UnrealComparaPorNumeroENaoCriaChave()
    {
        var (caixa, arquivo, ajuste) = Montar("[ScalabilityGroups]\nsg.ResolutionQuality=100.000000\nsg.ShadowQuality=3\n", MotorDeJogo.Unreal);
        using var _ = caixa;

        Assert.Equal(2, ajuste.Comparar(4).Count);
        Assert.DoesNotContain(ajuste.Comparar(4), o => o.Muda);
        Assert.Equal(0, ajuste.Aplicar(4));
        Assert.False(ajuste.PodeDesfazer);
        Assert.Equal(2, ajuste.Aplicar(0));
        Assert.Equal("[ScalabilityGroups]\nsg.ResolutionQuality=67\nsg.ShadowQuality=0\n", File.ReadAllText(arquivo));
    }

    [Fact]
    public void DesempenhoNaoAumentaNadaEQualidadeNaoReduz()
    {
        var (caixa, _, ajuste) = Montar("[ScalabilityGroups]\nsg.ResolutionQuality=60\nsg.ShadowQuality=4\n", MotorDeJogo.Unreal);
        using var __ = caixa;

        Assert.Equal("60", ajuste.Comparar(0).Single(o => o.Chave == "sg.ResolutionQuality").Novo);
        Assert.Equal("4", ajuste.Comparar(4).Single(o => o.Chave == "sg.ShadowQuality").Novo);
        Assert.Equal("100", ajuste.Comparar(4).Single(o => o.Chave == "sg.ResolutionQuality").Novo);
    }

    [Fact]
    public void LeAPastaDeInstalacaoRegistradaPelaRiot() =>
        Assert.Equal(@"D:\Jogos\Riot\VALORANT\live",
                     Jogos.PastaDaRiot("auto_patching_enabled_by_player: false\r\nproduct_install_full_path: \"D:/Jogos/Riot/VALORANT/live\"\r\n"));

    [Fact]
    public void AchaAsOpcoesDoValorantNaContaUsadaPorUltimo()
    {
        using var caixa = new Caixa();
        string jogo = Path.Combine(caixa.Pastas.Temp, "VALORANT"), local = Path.Combine(caixa.Pastas.Temp, "local");
        Directory.CreateDirectory(jogo);
        string Conta(string nome, int diasAtras)
        {
            string pasta = Path.Combine(local, "VALORANT", "Saved", "Config", nome, "Windows");
            Directory.CreateDirectory(pasta);
            string f = Path.Combine(pasta, "GameUserSettings.ini");
            File.WriteAllText(f, "[ScalabilityGroups]\nsg.ShadowQuality=1\n");
            File.SetLastWriteTimeUtc(f, DateTime.UtcNow.AddDays(-diasAtras));
            return f;
        }
        Conta("conta-antiga", 30);
        string atual = Conta("conta-atual", 1);

        Assert.Equal(atual, AjusteDeJogo.Localizar(new Jogo("Riot", "VALORANT", jogo, null), local, caixa.Pastas.Temp)!.Arquivo);
    }

    [Fact]
    public void AchaOArquivoDoProjetoUnreal()
    {
        using var caixa = new Caixa();
        string raiz = caixa.Pastas.Temp;
        string jogo = Path.Combine(raiz, "Windrose"), local = Path.Combine(raiz, "local");
        Directory.CreateDirectory(Path.Combine(jogo, "R5", "Content", "Paks"));
        string config = Path.Combine(local, "R5", "Saved", "Config", "Windows");
        Directory.CreateDirectory(config);
        var dados = new Jogo("Steam", "Windrose", jogo, null);

        Assert.Null(AjusteDeJogo.Localizar(dados, local, raiz));
        File.WriteAllText(Path.Combine(config, "GameUserSettings.ini"), "[ScalabilityGroups]\nsg.ShadowQuality=1\n");

        Assert.Equal(Path.Combine(config, "GameUserSettings.ini"), AjusteDeJogo.Localizar(dados, local, raiz)!.Arquivo);
    }
}

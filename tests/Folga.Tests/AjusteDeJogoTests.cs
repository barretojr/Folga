using Folga.Core;

namespace Folga.Tests;

public class AjusteDeJogoTests
{
    private const string Cfg = "[General]\r\nWindowMode=2\r\nWaitForVerticalSync=1\r\n[Performance]\r\nShadowQuality=2\r\n" +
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
        var (caixa, arquivo, ajuste) = Montar(Cfg, MotorDeJogo.GameCfg);
        using var _ = caixa;
        Assert.Equal("Média", ajuste.Comparar(4).Single(o => o.Chave == "CharacterQuality").AtualTexto);

        Assert.True(ajuste.Aplicar(0) > 0);
        Assert.Equal(Cfg.Replace("VerticalSync=1", "VerticalSync=0").Replace("ShadowQuality=2", "ShadowQuality=0")
                        .Replace("CharacterQuality=2", "CharacterQuality=0").Replace("FXAA=1", "FXAA=0"), File.ReadAllText(arquivo));

        // Aplicar de novo não pode trocar o "original" guardado.
        ajuste.Aplicar(4);
        ajuste.Desfazer();
        Assert.Equal(Cfg, File.ReadAllText(arquivo));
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
        Assert.Equal(@"D:\Jogos\Riot\Jogo\live",
                     Jogos.PastaDaRiot("auto_patching_enabled_by_player: false\r\nproduct_install_full_path: \"D:/Jogos/Riot/Jogo/live\"\r\n"));

    [Fact]
    public void ListaQualquerProdutoQueARiotRegistrar()
    {
        using var caixa = new Caixa();
        string raiz = caixa.Pastas.Temp, metadados = Path.Combine(raiz, "Metadata");
        string cliente = Path.Combine(raiz, "Riot Client", "RiotClientServices.exe");
        void Produto(string codigo, string instalado)
        {
            Directory.CreateDirectory(Path.Combine(metadados, codigo));
            File.WriteAllText(Path.Combine(metadados, codigo, codigo + ".product_settings.yaml"),
                              $"product_install_full_path: \"{instalado.Replace('\\', '/')}\"\n");
        }
        Produto("um.live", Directory.CreateDirectory(Path.Combine(raiz, "Primeiro Jogo", "live")).FullName);
        Produto("dois.live", Directory.CreateDirectory(Path.Combine(raiz, "Segundo Jogo")).FullName);
        Produto("dois.pbe", Directory.CreateDirectory(Path.Combine(raiz, "Teste")).FullName);
        Produto("apagado.live", Path.Combine(raiz, "Sumiu"));
        Produto("cliente.live", Directory.CreateDirectory(Path.GetDirectoryName(cliente)!).FullName);

        var jogos = Jogos.DaRiot(metadados, cliente);

        Assert.Equal(["Primeiro Jogo", "Segundo Jogo"], jogos.Select(j => j.Nome).Order());
        Assert.All(jogos, j => Assert.Equal(cliente, j.Abrir));
    }

    [Theory]
    [InlineData("\"C:\\Arquivos de Programas\\Loja\\Loja.exe\" %1", "C:\\Arquivos de Programas\\Loja\\Loja.exe")]
    [InlineData("C:\\Loja\\Loja.exe %1", "C:\\Loja\\Loja.exe")]
    [InlineData("rundll32", null)]
    public void LeOExecutavelDeUmComandoRegistrado(string comando, string? esperado) =>
        Assert.Equal(esperado, Jogos.ExecutavelDoComando(comando));

    [Fact]
    public void AchaAsOpcoesNaContaUsadaPorUltimoSemOlharONomeDoJogo()
    {
        using var caixa = new Caixa();
        string jogo = Path.Combine(caixa.Pastas.Temp, "Arena"), local = Path.Combine(caixa.Pastas.Temp, "local");
        Directory.CreateDirectory(Path.Combine(jogo, "live", "Projeto", "Content", "Paks"));
        string Conta(string pasta, string nome, int diasAtras)
        {
            string onde = Path.Combine(local, pasta, "Saved", "Config", nome, "Windows");
            Directory.CreateDirectory(onde);
            string f = Path.Combine(onde, "GameUserSettings.ini");
            File.WriteAllText(f, "[ScalabilityGroups]\nsg.ShadowQuality=1\n");
            File.SetLastWriteTimeUtc(f, DateTime.UtcNow.AddDays(-diasAtras));
            return f;
        }
        Conta("Arena", "conta-antiga", 30);
        string atual = Conta("Arena", "conta-atual", 5);
        Conta("Projeto", "de-outro-jogo", 1);

        Assert.Equal(atual, AjusteDeJogo.Localizar(new Jogo("Riot", "Arena", jogo, null), local, caixa.Pastas.Temp)!.Arquivo);
    }

    [Fact]
    public void ReconheceOGameCfgPeloConteudo()
    {
        using var caixa = new Caixa();
        string jogo = Path.Combine(caixa.Pastas.Temp, "Qualquer");
        string cfg = Path.Combine(jogo, "Config", "game.cfg");
        Directory.CreateDirectory(Path.GetDirectoryName(cfg)!);
        var dados = new Jogo("Outra", "Qualquer", jogo, null);

        File.WriteAllText(cfg, "[Video]\nLargura=1920\n");
        Assert.Null(AjusteDeJogo.Localizar(dados, caixa.Pastas.Temp, caixa.Pastas.Temp));

        File.WriteAllText(cfg, Cfg);
        Assert.Equal(MotorDeJogo.GameCfg, AjusteDeJogo.Localizar(dados, caixa.Pastas.Temp, caixa.Pastas.Temp)!.Motor);
    }

    [Fact]
    public void DizOQueFaltaEmCadaJogo()
    {
        using var caixa = new Caixa();
        string raiz = caixa.Pastas.Temp, local = Path.Combine(raiz, "local");
        Jogo Instalar(string nome, params string[] pastas)
        {
            foreach (var p in pastas) Directory.CreateDirectory(Path.Combine(raiz, nome, p));
            return new Jogo("Steam", nome, Path.Combine(raiz, nome), null);
        }
        Exame Ver(Jogo j) => AjusteDeJogo.Examinar(j, local, raiz);

        var unreal = Instalar("Novo", Path.Combine("NWX", "Content", "Paks"));
        Assert.Equal(EstadoDoJogo.AbraUmaVez, Ver(unreal).Estado);
        Directory.CreateDirectory(Path.Combine(local, "NWX", "Saved", "Config", "Windows"));
        Assert.Equal(EstadoDoJogo.FormatoProprio, Ver(unreal).Estado);

        // Alguns jogos guardam as opções dentro da própria instalação.
        var dentro = Instalar("Rocha", Path.Combine("FSD", "Content", "Paks"), Path.Combine("FSD", "Saved", "Config", "WindowsNoEditor"));
        File.WriteAllText(Path.Combine(dentro.Pasta, "FSD", "Saved", "Config", "WindowsNoEditor", "GameUserSettings.ini"),
                          "[ScalabilityGroups]\nsg.ShadowQuality=1\n");
        Assert.Equal(EstadoDoJogo.Pronto, Ver(dentro).Estado);

        var unity = Instalar("Unidade", "Unidade_Data");
        File.WriteAllText(Path.Combine(unity.Pasta, "Unidade_Data", "globalgamemanagers"), "");
        Assert.Equal((EstadoDoJogo.SemSuporte, "Unity"), (Ver(unity).Estado, Ver(unity).Motor));
    }

    [Fact]
    public void LeOsPacotesDoWingetExport() =>
        Assert.Contains("valve.steam", Instalador.IdsDoExport(
            """{"Sources":[{"Packages":[{"PackageIdentifier":"Valve.Steam"},{"PackageIdentifier":"Git.Git"}]}]}"""));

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

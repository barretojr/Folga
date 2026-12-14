using System.Text.Json;
using Folga.Core;

namespace Folga.Tests;

public class ConfiguracaoInicialTests
{
    [Fact]
    public void SoApareceNaPrimeiraAberturaNuncaParaQuemJaUsava()
    {
        Assert.False(ConfiguracaoInicial.DeveAparecer(new Config()));                              // sem informação: não incomoda
        Assert.True(ConfiguracaoInicial.DeveAparecer(new Config { ConfiguracaoInicialFeita = false }));
        Assert.False(ConfiguracaoInicial.DeveAparecer(new Config { ConfiguracaoInicialFeita = true }));
    }

    [Fact]
    public void TodaInstalacaoNovaVemPreparadaParaSeAtualizarSozinha()
    {
        var c = new Config();

        Assert.True(c.UsarInternet);
        Assert.True(c.AtualizarAoAbrir);
        Assert.True(c.AtualizarSemAtrapalhar);
    }

    [Fact]
    public void ConfigAntigaQueGuardouDesligadoContinuaDesligada()
    {
        // O config.json grava todos os campos: quem já escolheu desligar não é religado à força pelo novo padrão.
        var antiga = JsonSerializer.Deserialize<Config>("""{"AtualizarSemAtrapalhar":false}""")!;

        Assert.False(antiga.AtualizarSemAtrapalhar);
    }

    [Fact]
    public void ConfigDeUmaVersaoAntigaNaoDisparaOAssistente()
    {
        // O config.json de antes do assistente não tem o campo: tem de ler como "não sei", e não como "primeira vez".
        var antiga = JsonSerializer.Deserialize<Config>("""{"UsarInternet":true,"AvisarMemoria":false}""")!;

        Assert.Null(antiga.ConfiguracaoInicialFeita);
        Assert.False(ConfiguracaoInicial.DeveAparecer(antiga));
    }

    [Fact]
    public void ConcluirSemMexerNaoMudaNenhumPadrao()
    {
        var config = new Config();
        new ConfiguracaoInicial(config).Aplicar(config);

        var padrao = new Config { ConfiguracaoInicialFeita = true };
        Assert.Equal(JsonSerializer.Serialize(padrao), JsonSerializer.Serialize(config));
    }

    [Fact]
    public void AplicaAsEscolhasEEncerraOAssistente()
    {
        var config = new Config { ConfiguracaoInicialFeita = false };
        new ConfiguracaoInicial(config)
        {
            Internet = false, AtualizarAoAbrir = false, IaLigada = true, IaDiaria = true, ModoJogo = false, RegistrarFps = true,
        }.Aplicar(config);

        Assert.False(config.UsarInternet);
        Assert.False(config.AtualizarAoAbrir);
        Assert.True(config.IaLigada);
        Assert.True(config.IaAutomatica);
        Assert.False(config.ModoJogoAoJogar);
        Assert.True(config.RegistrarFps);
        Assert.False(ConfiguracaoInicial.DeveAparecer(config));
    }

    [Fact]
    public void IaDiariaSemIaLigadaNaoFicaLigada()
    {
        var config = new Config();
        new ConfiguracaoInicial(config) { IaLigada = false, IaDiaria = true }.Aplicar(config);

        Assert.False(config.IaAutomatica);
    }

    [Fact]
    public void TelemetriaEOferecidaENuncaLigaSozinha()
    {
        var config = new Config();
        Assert.True(ConfiguracaoInicial.OferecerTelemetria(config));
        new ConfiguracaoInicial(config).Aplicar(config);
        Assert.False(config.EnviarTelemetria);

        new ConfiguracaoInicial(config) { EnviarTelemetria = true }.Aplicar(config);
        Assert.True(config.EnviarTelemetria);
        new ConfiguracaoInicial(config) { Internet = false, EnviarTelemetria = true }.Aplicar(config);
        Assert.False(config.EnviarTelemetria);
    }
}

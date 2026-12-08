using System.Net;
using System.Security;

namespace Folga.Core;

public sealed record PlanoDeAplicacao(PerfilDoPc Perfil, IReadOnlyList<Otimizacao> Ligar, int PrecisamDeAdministrador);

public enum EntradaPeloLink { Entrou, Recusada, Vencida }

public sealed class SessaoEncerradaException() : Exception("A sessão acabou. Entre de novo.");

/// <summary>O que dá para fazer com a conta. Não sabe de tela, de HTTP nem de arquivo.</summary>
public sealed class ServicoDeConta(IContaNaNuvem nuvem, ILoginNaNuvem login, ICofreDaConta cofre, IOtimizador otimizador)
{
    public Conta? Atual => cofre.Ler();

    public async Task Entrar(CancellationToken ct) => cofre.Guardar(await login.Entrar(ct));

    /// <param name="confirmar">recebe o nome da conta; um site qualquer pode abrir um link, então a pessoa precisa dizer sim</param>
    public async Task<EntradaPeloLink> EntrarPeloLink(string codigo, Func<string, bool> confirmar, CancellationToken ct = default)
    {
        if (await nuvem.TrocarCodigo(codigo, null, ct) is not { } conta) return EntradaPeloLink.Vencida;
        if (!confirmar(conta.Nome))
        {
            await Encerrar(conta, ct);
            return EntradaPeloLink.Recusada;
        }
        cofre.Guardar(conta);
        return EntradaPeloLink.Entrou;
    }

    /// <returns>quantas otimizações foram junto</returns>
    public async Task<int> Salvar(Config config)
    {
        var ligadas = await Task.Run(() => Otimizador.Todas.Where(otimizador.Ligada).Select(o => o.Id).ToList());
        await ComSessao(async conta => { await nuvem.SalvarPerfil(conta, PerfilDoPc.De(config, ligadas)); return true; });
        return ligadas.Count;
    }

    /// <summary>O que mudaria neste PC, para a pessoa ver antes.</summary>
    /// <returns>null quando não há nada salvo</returns>
    public async Task<PlanoDeAplicacao?> Preparar(bool administrador)
    {
        if (await ComSessao(conta => nuvem.BaixarPerfil(conta)) is not { } perfil) return null;
        var faltam = await Task.Run(() => perfil.OtimizacoesConhecidas().Where(o => !otimizador.Ligada(o)).ToList());
        var podem = faltam.Where(o => administrador || !o.PrecisaAdmin).ToList();
        return new PlanoDeAplicacao(perfil, podem, faltam.Count - podem.Count);
    }

    /// <summary>Aplica o plano na configuração recebida; quem chama é que grava.</summary>
    /// <returns>os títulos que o Windows não deixou ligar</returns>
    public async Task<IReadOnlyList<string>> Aplicar(PlanoDeAplicacao plano, Config config)
    {
        var falhas = await Task.Run(() =>
        {
            var erros = new List<string>();
            foreach (var o in plano.Ligar)
            {
                try { otimizador.Aplicar(o); }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException or SecurityException or System.ComponentModel.Win32Exception)
                {
                    erros.Add(o.Titulo);
                }
            }
            return erros;
        });
        plano.Perfil.AplicarPreferencias(config);
        return falhas;
    }

    public async Task Sair(bool apagarConta)
    {
        if (cofre.Ler() is not { } conta) return;
        if (apagarConta) await ComSessao(async c => { await nuvem.Sair(c, apagarConta: true); return true; });
        else await Encerrar(conta, CancellationToken.None);
        cofre.Esquecer();
    }

    /// <summary>Sair deste PC vale mesmo sem internet; apagar a conta só vale se o servidor confirmar.</summary>
    private async Task Encerrar(Conta conta, CancellationToken ct)
    {
        try { await nuvem.Sair(conta, apagarConta: false, ct); }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException) { }
    }

    private async Task<T> ComSessao<T>(Func<Conta, Task<T>> acao)
    {
        var conta = cofre.Ler() ?? throw new SessaoEncerradaException();
        try { return await acao(conta); }
        catch (HttpRequestException e) when (e.StatusCode == HttpStatusCode.Unauthorized)
        {
            cofre.Esquecer();
            throw new SessaoEncerradaException();
        }
    }
}

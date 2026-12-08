using System.Buffers.Text;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Folga.Core;

public interface ILoginNaNuvem
{
    Task<Conta> Entrar(CancellationToken ct);
}

/// <summary>
/// Login começado no app: abre o navegador no servidor e espera a volta em 127.0.0.1 com um código de uso único.
/// Só quem tem o verificador, que não sai deste PC antes da troca, transforma o código em sessão.
/// </summary>
public sealed class LoginPeloNavegador(Uri servidor, IContaNaNuvem contas, Action<Uri> abrirNavegador) : ILoginNaNuvem
{
    public async Task<Conta> Entrar(CancellationToken ct)
    {
        string verificador = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
        string desafio = Base64Url.EncodeToString(SHA256.HashData(Encoding.UTF8.GetBytes(verificador)));
        var ouvinte = new TcpListener(IPAddress.Loopback, 0);
        ouvinte.Start();
        try
        {
            abrirNavegador(new Uri(servidor, $"/entrar/{((IPEndPoint)ouvinte.LocalEndpoint).Port}/{desafio}"));
            string codigo = await EsperarCodigo(ouvinte, ct);
            return await contas.TrocarCodigo(codigo, verificador, ct) ?? throw new HttpRequestException("O servidor recusou o login.");
        }
        finally { ouvinte.Stop(); }
    }

    /// <summary>O que o navegador mostra na volta, no mesmo visual do site. Sem nada de fora: tudo vem na própria página.</summary>
    private const string PaginaDePronto = """
        <!doctype html>
        <html lang="pt-BR">
        <meta charset="utf-8">
        <meta name="viewport" content="width=device-width, initial-scale=1">
        <title>Pronto · Folga</title>
        <link rel="icon" href="data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 512 512'%3E%3Crect width='512' height='512' rx='120' fill='%2374d99f'/%3E%3Cpath fill='%2308150e' d='M136 112h248v80H216v208h-80zM272 240h96v80h-96z'/%3E%3C/svg%3E">
        <style>
            body { background: radial-gradient(60rem 30rem at 50% -10rem, #1a2b22, transparent) no-repeat, #0f1110; color: #ecefec; font: 16px/1.5 'Segoe UI', system-ui, sans-serif; margin: 0; display: grid; place-items: center; min-height: 100vh; }
            main { background: #171a19; border: 1px solid #262b29; border-radius: 12px; padding: 2rem; width: min(24rem, calc(100vw - 3rem)); box-sizing: border-box; text-align: center; }
            h1 { font-size: 1.4rem; margin: .75rem 0 .5rem; }
            p { color: #96a09a; margin: 0; }
        </style>
        <main>
            <svg width="64" height="64" viewBox="0 0 512 512" aria-hidden="true"><rect width="512" height="512" rx="120" fill="#74d99f"/><path fill="#08150e" d="M136 112h248v80H216v208h-80zM272 240h96v80h-96z"/></svg>
            <h1>Pronto</h1>
            <p>Pode fechar esta aba e voltar ao Folga.</p>
        </main>
        """;

    private static async Task<string> EsperarCodigo(TcpListener ouvinte, CancellationToken ct)
    {
        while (true)
        {
            using var navegador = await ouvinte.AcceptTcpClientAsync(ct);
            try
            {
                using var limite = CancellationTokenSource.CreateLinkedTokenSource(ct);
                limite.CancelAfter(TimeSpan.FromSeconds(8));
                var fluxo = navegador.GetStream();
                using var leitor = new StreamReader(fluxo, Encoding.ASCII, leaveOpen: true);
                var achado = Regex.Match(await leitor.ReadLineAsync(limite.Token) ?? "", @"^GET /volta/([A-Za-z0-9_-]{43}) ");
                var corpo = Encoding.UTF8.GetBytes(achado.Success ? PaginaDePronto : "");
                var cabecalho = $"HTTP/1.1 {(achado.Success ? 200 : 404)} OK\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: {corpo.Length}\r\nConnection: close\r\n\r\n";
                await fluxo.WriteAsync(Encoding.ASCII.GetBytes(cabecalho), limite.Token);
                await fluxo.WriteAsync(corpo, limite.Token);
                if (achado.Success) return achado.Groups[1].Value;
            }
            catch (Exception e) when (e is IOException or OperationCanceledException && !ct.IsCancellationRequested) { }
        }
    }
}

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
                string texto = achado.Success ? "<h1>Pronto</h1><p>Pode fechar esta aba e voltar ao Folga.</p>" : "";
                var corpo = Encoding.UTF8.GetBytes("<!doctype html><meta charset=\"utf-8\">" + texto);
                var cabecalho = $"HTTP/1.1 {(achado.Success ? 200 : 404)} OK\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: {corpo.Length}\r\nConnection: close\r\n\r\n";
                await fluxo.WriteAsync(Encoding.ASCII.GetBytes(cabecalho), limite.Token);
                await fluxo.WriteAsync(corpo, limite.Token);
                if (achado.Success) return achado.Groups[1].Value;
            }
            catch (Exception e) when (e is IOException or OperationCanceledException && !ct.IsCancellationRequested) { }
        }
    }
}

using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Folga.Core;

/// <summary>
/// Servidor mínimo só em 127.0.0.1 para o plugin do Ulanzi Deck. Todo pedido precisa da senha gravada em
/// %AppData%\Folga\api.json, no cabeçalho X-Folga: uma página na internet não consegue lê-la nem enviá-la.
/// </summary>
public sealed class ApiLocal : IDisposable
{
    private readonly TcpListener _ouvinte;
    private readonly CancellationTokenSource _fim = new();
    private readonly Func<string, string, string, Task<string?>> _atender;
    private readonly string _senha;

    public int Porta { get; }

    /// <param name="atender">(método, caminho, valor) → JSON de resposta; null = não existe</param>
    public ApiLocal(Func<string, string, string, Task<string?>> atender, string? arquivo = null, int porta = 47810)
    {
        _atender = atender;
        _senha = Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
        _ouvinte = new TcpListener(IPAddress.Loopback, porta);
        _ouvinte.Start();
        Porta = ((IPEndPoint)_ouvinte.LocalEndpoint).Port;

        string destino = arquivo ?? Path.Combine(Config.Pasta, "api.json");
        Directory.CreateDirectory(Path.GetDirectoryName(destino)!);
        if (Config.PodeGravar(destino)) File.WriteAllText(destino, JsonSerializer.Serialize(new { porta = Porta, senha = _senha }));
        _ = Aceitar();
    }

    private async Task Aceitar()
    {
        while (!_fim.IsCancellationRequested)
        {
            try { _ = Responder(await _ouvinte.AcceptTcpClientAsync(_fim.Token)); }
            catch (Exception e) when (e is OperationCanceledException or SocketException or ObjectDisposedException) { return; }
        }
    }

    private async Task Responder(TcpClient cliente)
    {
        using (cliente)
        using (var prazo = new CancellationTokenSource(TimeSpan.FromSeconds(10)))
        {
            try
            {
                var fluxo = cliente.GetStream();
                var buffer = new byte[4096];
                int n = 0;
                string pedido = "";
                while (n < buffer.Length && !pedido.Contains("\r\n\r\n"))
                {
                    int lido = await fluxo.ReadAsync(buffer.AsMemory(n), prazo.Token);
                    if (lido == 0) return;
                    n += lido;
                    pedido = Encoding.ASCII.GetString(buffer, 0, n);
                }
                var linhas = pedido.Split("\r\n");
                var primeira = linhas[0].Split(' ');
                if (primeira.Length < 2) return;
                string? senha = linhas.FirstOrDefault(l => l.StartsWith("X-Folga:", StringComparison.OrdinalIgnoreCase))?[8..].Trim();

                int status = 403;
                string corpo = "{}";
                if (senha != null && CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(senha), Encoding.ASCII.GetBytes(_senha)))
                {
                    var partes = primeira[1].Split('?', 2);
                    string valor = partes.Length > 1 && partes[1].StartsWith("v=") ? Uri.UnescapeDataString(partes[1][2..]) : "";
                    var resposta = await _atender(primeira[0], partes[0], valor);
                    (status, corpo) = resposta == null ? (404, "{}") : (200, resposta);
                }
                var bytes = Encoding.UTF8.GetBytes(corpo);
                var cabecalho = $"HTTP/1.1 {status} OK\r\nContent-Type: application/json; charset=utf-8\r\nContent-Length: {bytes.Length}\r\nConnection: close\r\n\r\n";
                using var envio = new CancellationTokenSource(TimeSpan.FromSeconds(10));
                await fluxo.WriteAsync(Encoding.ASCII.GetBytes(cabecalho), envio.Token);
                await fluxo.WriteAsync(bytes, envio.Token);
            }
            catch (Exception e) when (e is IOException or OperationCanceledException or SocketException) { }
        }
    }

    public void Dispose()
    {
        _fim.Cancel();
        _ouvinte.Stop();
    }
}

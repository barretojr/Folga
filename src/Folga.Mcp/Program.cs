using Folga.Core;

if (args is ["--ponte", var acao, var pedido, var resposta]) return await PonteDeIa.Atender(acao, pedido, resposta);
Calculadora.CarregarDoCache();
await ServidorMcp.RodarNoConsole(typeof(ServidorMcp).Assembly.GetName().Version?.ToString(3) ?? "1.0.0");
return 0;

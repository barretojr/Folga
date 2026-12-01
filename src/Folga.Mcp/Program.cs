using Folga.Core;

await ServidorMcp.RodarNoConsole(typeof(ServidorMcp).Assembly.GetName().Version?.ToString(3) ?? "1.0.0");

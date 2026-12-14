using System.Diagnostics;
using System.Windows;
using Folga.Core;

namespace Folga;

public partial class MainWindow
{
    private void MostrarFalha()
    {
        var falhas = Falhas.Listar();
        FaixaFalha.Visibility = falhas.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        FalhaTexto.Text = "O Folga teve um erro. O relatório, sem seu nome de usuário, " +
                          (_app.Config.EnviarTelemetria ? "vai no próximo envio ao projeto." : "ficou só neste PC.");
    }

    private void VerFalha_Click(object sender, RoutedEventArgs e)
    {
        if (Falhas.Listar().FirstOrDefault() is not { } arquivo) return;
        string bloco = Path.Combine(Environment.SystemDirectory, "notepad.exe");
        Process.Start(new ProcessStartInfo(bloco, $"\"{arquivo}\"") { UseShellExecute = false })?.Dispose();
    }

    private void EnviarFalha_Click(object sender, RoutedEventArgs e)
    {
        if (Falhas.Listar().FirstOrDefault() is not { } arquivo) return;
        if (!Confirmar("Enviar o relatório?",
                "O texto vai para a área de transferência e o GitHub abre numa nova issue: cole com Ctrl+V. " +
                "Issues são públicas, então leia antes de enviar.", "Copiar e abrir")) return;
        try
        {
            System.Windows.Clipboard.SetText("```\n" + File.ReadAllText(arquivo) + "\n```");
            AbrirNoNavegador(Atualizacao.Repositorio + "/issues/new");
        }
        catch (Exception ex) when (ex is IOException or System.Runtime.InteropServices.ExternalException)
        {
            FalhaTexto.Text = "Não consegui copiar. Use \"Ver relatório\" e copie de lá.";
        }
    }

    private void DescartarFalha_Click(object sender, RoutedEventArgs e)
    {
        Falhas.Descartar();
        MostrarFalha();
    }
}
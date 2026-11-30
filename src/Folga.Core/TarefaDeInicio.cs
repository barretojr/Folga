using System.Runtime.InteropServices;
using System.Security;
using System.Security.Principal;

namespace Folga.Core;

/// <summary>
/// "Abrir com o Windows" da versão instalada. A chave Run não consegue abrir programas de administrador,
/// então usa uma tarefa agendada no logon, com privilégios elevados e sem pedido do UAC a cada vez.
/// Só deve ser usada para um .exe em Arquivos de Programas, que um programa comum não consegue trocar.
/// </summary>
public static class TarefaDeInicio
{
    private const string Nome = "Folga";

    public static string Xml(string exe, string usuario) => $"""
        <Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
          <Triggers>
            <LogonTrigger><Enabled>true</Enabled><UserId>{SecurityElement.Escape(usuario)}</UserId></LogonTrigger>
          </Triggers>
          <Principals>
            <Principal id="Author">
              <UserId>{SecurityElement.Escape(usuario)}</UserId>
              <LogonType>InteractiveToken</LogonType>
              <RunLevel>HighestAvailable</RunLevel>
            </Principal>
          </Principals>
          <Settings>
            <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
            <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
            <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
            <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
            <Priority>5</Priority>
          </Settings>
          <Actions Context="Author">
            <Exec><Command>{SecurityElement.Escape(exe)}</Command><Arguments>--tray</Arguments></Exec>
          </Actions>
        </Task>
        """;

    private static dynamic Pasta()
    {
        dynamic agendador = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service", throwOnError: true)!)!;
        agendador.Connect();
        return agendador.GetFolder("\\");
    }

    public static bool Existe(string exe)
    {
        try
        {
            string comando = Pasta().GetTask(Nome).Definition.Actions.Item(1).Path;
            return comando.Equals(exe, StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception e) when (e is COMException or IOException or UnauthorizedAccessException) { return false; }
    }

    public static void Criar(string exe)
    {
        string usuario = WindowsIdentity.GetCurrent().Name;
        // 6 = criar ou atualizar; 3 = só com o usuário logado (sem guardar senha).
        Pasta().RegisterTask(Nome, Xml(exe, usuario), 6, null, null, 3, null);
    }

    public static void Remover()
    {
        try { Pasta().DeleteTask(Nome, 0); }
        catch (Exception e) when (e is COMException or IOException) { /* não existia */ }
    }
}

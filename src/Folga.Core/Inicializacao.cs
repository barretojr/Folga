// Adaptado de StartupManager.cs do ResetExplode (MIT, © Gustavo): lista e liga/desliga; não remove nada.
using System.Diagnostics;
using Microsoft.Win32;

namespace Folga.Core;

public sealed class ItemInicializacao
{
    public required string Nome { get; init; }
    public required string Comando { get; init; }
    public bool TodosUsuarios { get; init; }   // alterar precisa de administrador
    public bool Ativo { get; set; }
    public string Detalhe { get; init; } = "";
    internal string Tipo { get; init; } = "";  // Run | Run32 | StartupFolder
    internal string Chave { get; init; } = ""; // nome do valor em StartupApproved
}

/// <summary>
/// Programas que abrem com o Windows. Desativar grava a mesma marca que o Gerenciador de Tarefas usa,
/// então dá para religar por aqui ou por lá.
/// </summary>
public static class Inicializacao
{
    private const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string Aprovados = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\";

    public static List<ItemInicializacao> Listar()
    {
        var lista = new List<ItemInicializacao>();
        LerRegistro(lista, RegistryHive.CurrentUser, RegistryView.Default, "Run", false);
        LerRegistro(lista, RegistryHive.LocalMachine, RegistryView.Registry64, "Run", true);
        LerRegistro(lista, RegistryHive.LocalMachine, RegistryView.Registry32, "Run32", true);
        LerPasta(lista, Environment.GetFolderPath(Environment.SpecialFolder.Startup), false);
        LerPasta(lista, Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup), true);
        return lista.OrderByDescending(e => e.Ativo).ThenBy(e => e.Nome, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    private static void LerRegistro(List<ItemInicializacao> lista, RegistryHive hive, RegistryView view, string tipo, bool maquina)
    {
        try
        {
            using var chave = RegistryKey.OpenBaseKey(hive, view).OpenSubKey(Run);
            if (chave == null) return;
            foreach (var nome in chave.GetValueNames().Where(n => n.Length > 0))
            {
                string cmd = chave.GetValue(nome)?.ToString() ?? "";
                lista.Add(new ItemInicializacao
                {
                    Nome = nome, Comando = cmd, TodosUsuarios = maquina, Tipo = tipo, Chave = nome,
                    Ativo = EstaAtivo(maquina, tipo, nome), Detalhe = Descrever(Executavel(cmd)),
                });
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException) { }
    }

    private static void LerPasta(List<ItemInicializacao> lista, string pasta, bool maquina)
    {
        try
        {
            if (string.IsNullOrEmpty(pasta) || !Directory.Exists(pasta)) return;
            foreach (var arquivo in Directory.GetFiles(pasta))
            {
                string nome = Path.GetFileName(arquivo);
                if (nome.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase)) continue;
                lista.Add(new ItemInicializacao
                {
                    Nome = Path.GetFileNameWithoutExtension(nome), Comando = arquivo, TodosUsuarios = maquina,
                    Tipo = "StartupFolder", Chave = nome, Ativo = EstaAtivo(maquina, "StartupFolder", nome),
                });
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    // 02/06 = ativado, 03/07 = desativado; sem valor = ativado.
    private static bool EstaAtivo(bool maquina, string tipo, string nome)
    {
        try
        {
            using var k = (maquina ? Registry.LocalMachine : Registry.CurrentUser).OpenSubKey(Aprovados + tipo);
            return k?.GetValue(nome) is not byte[] { Length: > 0 } b || (b[0] & 1) == 0;
        }
        catch { return true; }
    }

    public static void Definir(ItemInicializacao item, bool ativo)
    {
        var dados = new byte[12];
        dados[0] = ativo ? (byte)2 : (byte)3;
        if (!ativo) BitConverter.GetBytes(DateTime.UtcNow.ToFileTimeUtc()).CopyTo(dados, 4);
        using var k = (item.TodosUsuarios ? Registry.LocalMachine : Registry.CurrentUser).CreateSubKey(Aprovados + item.Tipo);
        k.SetValue(item.Chave, dados, RegistryValueKind.Binary);
        item.Ativo = ativo;
    }

    public static string? Executavel(string comando)
    {
        string cmd = Environment.ExpandEnvironmentVariables(comando.Trim());
        if (cmd.Length == 0) return null;
        if (cmd[0] == '"')
        {
            int fim = cmd.IndexOf('"', 1);
            return fim > 1 ? cmd[1..fim] : null;
        }
        int exe = cmd.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
        return exe > 0 ? cmd[..(exe + 4)] : cmd.Split(' ')[0];
    }

    private static string Descrever(string? exe)
    {
        try
        {
            if (exe == null || !File.Exists(exe)) return "";
            var v = FileVersionInfo.GetVersionInfo(exe);
            return string.Join(" · ", new[] { v.FileDescription, v.CompanyName }
                .Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s!.Trim()).Distinct());
        }
        catch { return ""; }
    }
}

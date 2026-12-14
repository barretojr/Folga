// O que abre junto com o Windows. Escrito a partir do funcionamento documentado do Windows:
// chaves "Run", pastas "Inicializar" e a marca "StartupApproved", a mesma que o Gerenciador de Tarefas usa.
using System.Diagnostics;
using Microsoft.Win32;

namespace Folga.Core;

public sealed class ItemInicializacao
{
    public required string Nome { get; init; }
    public required string Comando { get; init; }
    public required string Detalhe { get; init; }
    public required bool TodosUsuarios { get; init; }
    public required bool Ativo { get; init; }

    /// <summary>Onde fica a marca de ligado/desligado deste item, e com que nome.</summary>
    internal LocalDaMarca Marca { get; init; } = null!;
    internal string NomeDaMarca { get; init; } = "";
}

internal sealed record LocalDaMarca(RegistryHive Colmeia, string Chave);

/// <summary>Uma lista de programas no registro e a chave com as marcas dela.</summary>
public sealed record ListaNoRegistro(RegistryHive Colmeia, RegistryView Visao, string Programas, string Marcas, string Origem);

/// <summary>Uma pasta "Inicializar" e a chave com as marcas dela.</summary>
public sealed record PastaDeInicio(string Pasta, RegistryHive Colmeia, string Marcas);

/// <summary>Lista, liga e desliga. Nunca apaga a entrada: desligar é só marcar.</summary>
public static class Inicializacao
{
    private const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string Aprovados = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\";

    private static ListaNoRegistro[] Registro =>
    [
        new(RegistryHive.CurrentUser, RegistryView.Registry64, Run, Aprovados + "Run", "Registro do usuário"),
        new(RegistryHive.LocalMachine, RegistryView.Registry64, Run, Aprovados + "Run", "Registro do computador"),
        new(RegistryHive.LocalMachine, RegistryView.Registry32, Run, Aprovados + "Run32", "Registro do computador (32 bits)"),
    ];

    private static PastaDeInicio[] Pastas =>
    [
        new(Environment.GetFolderPath(Environment.SpecialFolder.Startup), RegistryHive.CurrentUser, Aprovados + "StartupFolder"),
        new(Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup), RegistryHive.LocalMachine, Aprovados + "StartupFolder"),
    ];

    public static List<ItemInicializacao> Listar() => Listar(Registro, Pastas);

    public static List<ItemInicializacao> Listar(IEnumerable<ListaNoRegistro> listas, IEnumerable<PastaDeInicio> pastas)
    {
        var itens = new List<ItemInicializacao>();
        foreach (var lista in listas)
        {
            using var raiz = RegistryKey.OpenBaseKey(lista.Colmeia, lista.Visao);
            using var chave = raiz.OpenSubKey(lista.Programas);
            foreach (var nome in chave?.GetValueNames() ?? [])
            {
                if (nome.Length == 0 || chave!.GetValue(nome) is not string comando || comando.Length == 0) continue;
                itens.Add(Novo(nome, comando, lista.Origem, lista.Colmeia, lista.Marcas, nome));
            }
        }
        foreach (var pasta in pastas)
        {
            if (!Directory.Exists(pasta.Pasta)) continue;
            foreach (var arquivo in Directory.EnumerateFiles(pasta.Pasta))
            {
                string nome = Path.GetFileName(arquivo);
                if (nome.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase)) continue;
                itens.Add(Novo(Path.GetFileNameWithoutExtension(arquivo), arquivo, "Pasta Inicializar", pasta.Colmeia, pasta.Marcas, nome));
            }
        }
        return itens.OrderBy(i => i.Nome, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    private static ItemInicializacao Novo(string nome, string comando, string origem, RegistryHive colmeia, string marcas, string nomeDaMarca)
    {
        string programa = Executavel(Environment.ExpandEnvironmentVariables(comando));
        string empresa = Empresa(programa);
        if (Sobrou(programa)) origem = "o programa não está mais no disco · " + origem;
        return new ItemInicializacao
        {
            Nome = nome,
            Comando = comando,
            Detalhe = empresa.Length > 0 ? $"{empresa} · {origem}" : origem,
            TodosUsuarios = colmeia == RegistryHive.LocalMachine,
            Ativo = Ligado(colmeia, marcas, nomeDaMarca),
            Marca = new LocalDaMarca(colmeia, marcas),
            NomeDaMarca = nomeDaMarca,
        };
    }

    /// <summary>Caminho completo para um arquivo que não existe: em geral sobra de programa desinstalado.</summary>
    public static bool Sobrou(string programa) =>
        programa.Length > 3 && programa[1] == ':' && Path.GetPathRoot(programa) is { } raiz && Directory.Exists(raiz) &&
        !File.Exists(programa) && !File.Exists(programa + ".exe");

    private static string Empresa(string arquivo)
    {
        try { return File.Exists(arquivo) ? FileVersionInfo.GetVersionInfo(arquivo).CompanyName?.Trim() ?? "" : ""; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return ""; }
    }

    /// <summary>O programa dentro de uma linha de comando, com ou sem aspas.</summary>
    public static string Executavel(string linha)
    {
        linha = linha.Trim();
        if (linha.StartsWith('"'))
        {
            int fecha = linha.IndexOf('"', 1);
            return fecha > 0 ? linha[1..fecha] : linha[1..];
        }
        // Sem aspas o caminho pode ter espaços: vai até o ".exe".
        int exe = linha.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
        if (exe >= 0) return linha[..(exe + 4)];
        int espaco = linha.IndexOf(' ');
        return espaco > 0 ? linha[..espaco] : linha;
    }

    // A marca tem 12 bytes: o primeiro é par quando ligado e ímpar quando desligado; os 8 últimos, a hora em que desligou.
    private static bool Ligado(RegistryHive colmeia, string marcas, string nome)
    {
        using var raiz = RegistryKey.OpenBaseKey(colmeia, RegistryView.Registry64);
        using var chave = raiz.OpenSubKey(marcas);
        return chave?.GetValue(nome) is not byte[] { Length: > 0 } marca || (marca[0] & 1) == 0;
    }

    /// <summary>Itens de todos os usuários exigem administrador (lança UnauthorizedAccessException ou SecurityException).</summary>
    public static void Definir(ItemInicializacao item, bool ativo)
    {
        var marca = new byte[12];
        marca[0] = (byte)(ativo ? 2 : 3);
        if (!ativo) BitConverter.TryWriteBytes(marca.AsSpan(4), DateTime.UtcNow.ToFileTimeUtc());

        using var raiz = RegistryKey.OpenBaseKey(item.Marca.Colmeia, RegistryView.Registry64);
        using var chave = raiz.CreateSubKey(item.Marca.Chave);
        chave.SetValue(item.NomeDaMarca, marca, RegistryValueKind.Binary);
    }
}

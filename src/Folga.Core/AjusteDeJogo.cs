using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Folga.Core;

/// <summary>Uma opção gráfica: como está e como ficaria.</summary>
public sealed record Opcao(string Nome, string Secao, string Chave, string Atual, string Novo, string AtualTexto, string NovoTexto)
{
    public bool Muda => !Mesmo(Atual, Novo);

    internal static bool Mesmo(string a, string b) =>
        double.TryParse(a, NumberStyles.Float, CultureInfo.InvariantCulture, out var x) &&
        double.TryParse(b, NumberStyles.Float, CultureInfo.InvariantCulture, out var y)
            ? Math.Abs(x - y) < 0.001 : a == b;
}

/// <summary>Formato em que o jogo guarda as opções. É reconhecido pelo que está no disco, nunca pelo nome do jogo.</summary>
public enum MotorDeJogo { GameCfg, Unreal, Unity }

public enum EstadoDoJogo { Pronto, AbraUmaVez, FormatoProprio, SemSuporte }

/// <param name="Motor">"Unreal", "Unity"... ou vazio quando não identificado</param>
public sealed record Exame(EstadoDoJogo Estado, string Motor, AjusteDeJogo? Ajuste = null);

/// <summary>
/// Lê e ajusta o arquivo de opções gráficas de um jogo. Só troca chaves que já existem, nunca com o jogo aberto,
/// e guarda o valor original de cada uma para desfazer. Não toca no jogo rodando.
/// </summary>
public sealed class AjusteDeJogo
{
    public static readonly string[] Niveis = ["Máximo desempenho", "Desempenho", "Equilibrado", "Qualidade", "Máxima qualidade"];

    private static readonly string[] Quantidade = ["Muito baixa", "Baixa", "Média", "Alta", "Muito alta"];
    private static readonly string[] Unreal = ["Baixo", "Médio", "Alto", "Épico", "Cinemático"];
    private static readonly int[] NivelUnreal = [0, 1, 2, 2, 3];
    private static readonly int[] EscalaUnreal = [67, 75, 85, 100, 100];

    private static readonly (string Chave, string Nome)[] GruposUnreal =
    [
        ("sg.ViewDistanceQuality", "Distância de visão"), ("sg.AntiAliasingQuality", "Anti-aliasing"),
        ("sg.ShadowQuality", "Sombras"), ("sg.GlobalIlluminationQuality", "Iluminação global"),
        ("sg.ReflectionQuality", "Reflexos"), ("sg.PostProcessQuality", "Pós-processamento"),
        ("sg.TextureQuality", "Texturas"), ("sg.EffectsQuality", "Efeitos"), ("sg.FoliageQuality", "Vegetação"),
        ("sg.ShadingQuality", "Sombreamento"), ("sg.LandscapeQuality", "Terreno"),
    ];

    // Nomes que, juntos no registro de um jogo Unity, mostram que as opções abaixo e os valores delas valem.
    private static readonly string[] MarcasDoUnity = ["ShadowQuality", "ClutterQuality", "PointLightShadows", "DistantShadows"];

    // Opções no registro: nome, rótulo e o valor de cada nível (0 a 4).
    private static readonly (string Chave, string Nome, int[] PorNivel)[] OpcoesDoUnity =
    [
        ("ShadowQuality", "Qualidade da sombra", [0, 1, 1, 2, 2]),
        ("LodBias", "Distância e detalhe do desenho", [0, 1, 2, 2, 3]),
        ("ClutterQuality", "Vegetação e objetos no chão", [0, 1, 2, 3, 3]),
        ("PointLights", "Luzes pontuais", [0, 1, 2, 3, 3]),
        ("PointLightShadows", "Sombras das luzes pontuais", [0, 1, 1, 2, 3]),
        ("Lights", "Luzes de partículas", [0, 1, 1, 2, 2]),
        ("ClothQuality", "Qualidade dos panos", [0, 0, 1, 2, 3]),
        ("DistantShadows", "Sombras distantes", [0, 0, 1, 1, 1]),
        ("Tesselation", "Tesselação", [0, 0, 1, 1, 1]),
        ("SoftPart", "Partículas suaves", [0, 0, 1, 1, 1]),
        ("SunShafts", "Raios de sol", [0, 0, 1, 1, 1]),
        ("Bloom", "Brilho (bloom)", [0, 1, 1, 1, 1]),
        ("DOF", "Desfoque de profundidade", [0, 0, 0, 1, 1]),
        ("AntiAliasing", "Anti-aliasing", [0, 1, 1, 1, 1]),
    ];

    public string Arquivo { get; }
    public MotorDeJogo Motor { get; }
    private readonly string _copia;

    public AjusteDeJogo(string arquivo, MotorDeJogo motor, string? pastaDeCopias = null)
    {
        (Arquivo, Motor) = (arquivo, motor);
        string nome = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(arquivo.ToUpperInvariant())))[..16];
        _copia = Path.Combine(pastaDeCopias ?? Path.Combine(Config.Pasta, "jogos"), nome + ".json");
    }

    public bool PodeDesfazer => File.Exists(_copia);

    /// <summary>Acha o arquivo de opções, ou null se o Folga não sabe ler este jogo (ou ele nunca foi aberto).</summary>
    public static AjusteDeJogo? Localizar(Jogo jogo, string? localAppData = null, string? documentos = null, string? pastaDeCopias = null) =>
        Examinar(jogo, localAppData, documentos, pastaDeCopias).Ajuste;

    /// <summary>Diz se dá para ajustar o jogo e, quando não dá, o que falta.</summary>
    public static Exame Examinar(Jogo jogo, string? localAppData = null, string? documentos = null, string? pastaDeCopias = null)
    {
        localAppData ??= Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        documentos ??= Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        try
        {
            if (!Directory.Exists(jogo.Pasta)) return new Exame(EstadoDoJogo.SemSuporte, "");

            string cfg = Path.Combine(jogo.Pasta, "Config", "game.cfg");
            if (File.Exists(cfg) && File.ReadAllText(cfg) is var texto &&
                texto.Contains("[Performance]", StringComparison.Ordinal) && texto.Contains("CharacterQuality=", StringComparison.Ordinal))
                return new Exame(EstadoDoJogo.Pronto, "game.cfg", new AjusteDeJogo(cfg, MotorDeJogo.GameCfg, pastaDeCopias));

            if (ChaveDoUnity(jogo.Pasta) is { } chave)
                return new Exame(EstadoDoJogo.Pronto, "Unity", new AjusteDeJogo(chave, MotorDeJogo.Unity, pastaDeCopias));

            var projetos = Projetos(jogo.Pasta);
            string[] raizes = [localAppData, Path.Combine(documentos, "My Games")];
            // %LocalAppData%, Documentos\My Games e, em alguns jogos, dentro da própria instalação.
            List<string> NasPastasDoUsuario(IEnumerable<string> nomes)
            {
                var validos = nomes.Where(n => n.Length > 0 && n.IndexOfAny(Path.GetInvalidFileNameChars()) < 0)
                                   .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                return raizes.SelectMany(r => validos.Select(n => Path.Combine(r, n))).ToList();
            }
            static List<string> Configs(IEnumerable<string> bases) =>
                bases.Select(b => Path.Combine(b, "Saved", "Config")).Where(Directory.Exists).ToList();

            var doJogo = Configs(NasPastasDoUsuario([jogo.Nome, Path.GetFileName(jogo.Pasta)]).Concat(projetos));
            // O nome do projeto pode se repetir entre jogos: só vale se nada com o nome do próprio jogo servir.
            var doProjeto = Configs(NasPastasDoUsuario(projetos.Select(p => Path.GetFileName(p)!)));

            if ((MaisRecente(doJogo) ?? MaisRecente(doProjeto)) is { } arquivo)
                return new Exame(EstadoDoJogo.Pronto, "Unreal", new AjusteDeJogo(arquivo, MotorDeJogo.Unreal, pastaDeCopias));
            if (projetos.Count == 0) return new Exame(EstadoDoJogo.SemSuporte, OutroMotor(jogo.Pasta));
            // A pasta Config existe: o jogo já foi aberto e não usa o arquivo padrão.
            return new Exame(doJogo.Count + doProjeto.Count > 0 ? EstadoDoJogo.FormatoProprio : EstadoDoJogo.AbraUmaVez, "Unreal");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException
                                    or System.Security.SecurityException)
        {
            return new Exame(EstadoDoJogo.SemSuporte, "");
        }
    }

    // Alguns jogos guardam uma pasta por conta dentro de Config: vale a usada por último.
    private static string? MaisRecente(List<string> configs)
    {
        var opcoes = new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 2, IgnoreInaccessible = true };
        return configs.SelectMany(c => Directory.EnumerateFiles(c, "GameUserSettings.ini", opcoes))
                      .Where(f => File.ReadAllText(f).Contains("sg.", StringComparison.Ordinal))
                      .OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
    }

    /// <summary>O Unity anota empresa e produto em "jogo_Data\app.info", e usa os dois como chave no registro.</summary>
    private static string? ChaveDoUnity(string pasta)
    {
        foreach (var dados in Directory.GetDirectories(pasta, "*_Data"))
        {
            string info = Path.Combine(dados, "app.info");
            if (!File.Exists(info)) continue;
            var partes = File.ReadLines(info).Take(2).Select(l => l.Trim()).ToList();
            if (partes.Count < 2 || partes.Any(p => p.Length == 0 || p.Contains('\\'))) continue;
            string chave = $@"Software\{partes[0]}\{partes[1]}";
            if (RegistroDoUnity.TemTodas(chave, MarcasDoUnity)) return chave;
        }
        return null;
    }

    private static bool PastaDoMotor(string d) => Path.GetFileName(d).Equals("Engine", StringComparison.OrdinalIgnoreCase);

    /// <summary>Projetos Unreal 4 e 5: pasta (fora a do motor) que tem Content\Paks, na raiz do jogo ou um nível abaixo.</summary>
    private static List<string> Projetos(string pasta)
    {
        var primeiro = Directory.GetDirectories(pasta).Where(d => !PastaDoMotor(d)).ToList();
        var segundo = primeiro.SelectMany(d => Directory.GetDirectories(d).Where(x => !PastaDoMotor(x)));
        return primeiro.Concat(segundo).Where(d => Directory.Exists(Path.Combine(d, "Content", "Paks"))).ToList();
    }

    private static string OutroMotor(string pasta)
    {
        if (Directory.GetDirectories(pasta, "*_Data").Any(d => File.Exists(Path.Combine(d, "globalgamemanagers")) ||
                                                              File.Exists(Path.Combine(d, "data.unity3d")))) return "Unity";
        return Directory.Exists(Path.Combine(pasta, "game", "bin")) ? "Source 2" : "";
    }

    /// <summary>Cada opção conhecida que existe no arquivo, com o valor do nível escolhido (0 a 4).</summary>
    public List<Opcao> Comparar(int nivel)
    {
        nivel = Math.Clamp(nivel, 0, Niveis.Length - 1);
        var valores = Motor == MotorDeJogo.Unity ? RegistroDoUnity.Ler(Arquivo) : Ler(File.ReadAllLines(Arquivo));
        var saida = new List<Opcao>();

        void Somar(string nome, string secao, string chave, int novo, Func<string, string> texto)
        {
            if (!valores.TryGetValue((secao, chave), out var atual)) return;
            // Quem pede desempenho nunca pode ficar mais pesado do que estava, nem quem pede qualidade mais feio.
            string n = novo.ToString(CultureInfo.InvariantCulture);
            if (double.TryParse(atual, NumberStyles.Float, CultureInfo.InvariantCulture, out var antes) &&
                ((nivel < 2 && antes < novo) || (nivel > 2 && antes > novo))) n = atual;
            saida.Add(new Opcao(nome, secao, chave, atual, n, texto(atual), texto(n)));
        }
        static string DaLista(string[] nomes, string v) => int.TryParse(v, out int i) && i >= 0 && i < nomes.Length ? nomes[i] : v;
        static string Ligado(string v) => v == "1" ? "Ligado" : v == "0" ? "Desligado" : v;

        if (Motor == MotorDeJogo.Unity)
        {
            string[] nomes = ["Baixo", "Médio", "Alto", "Muito alto"];
            foreach (var (chave, nome, porNivel) in OpcoesDoUnity)
            {
                int topo = porNivel[^1];
                Somar(nome, "", chave, porNivel[nivel], v => topo == 1 ? Ligado(v) : DaLista(nomes, v));
            }
        }
        else if (Motor == MotorDeJogo.GameCfg)
        {
            Somar("Qualidade dos personagens", "Performance", "CharacterQuality", nivel, v => DaLista(Quantidade, v));
            Somar("Qualidade do cenário", "Performance", "EnvironmentQuality", nivel, v => DaLista(Quantidade, v));
            Somar("Qualidade dos efeitos", "Performance", "EffectsQuality", nivel, v => DaLista(Quantidade, v));
            Somar("Sombras", "Performance", "ShadowQuality", nivel, v => v == "0" ? "Desligadas" : DaLista(Quantidade, v));
            Somar("Anti-aliasing", "Performance", "EnableFXAA", nivel >= 2 ? 1 : 0, Ligado);
            Somar("Sincronização vertical", "General", "WaitForVerticalSync", 0, Ligado);
        }
        else
        {
            const string grupo = "ScalabilityGroups";
            Somar("Escala de resolução", grupo, "sg.ResolutionQuality", EscalaUnreal[nivel],
                  v => double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out var p) ? $"{p:0}%" : v);
            foreach (var (chave, nome) in GruposUnreal)
                Somar(nome, grupo, chave, NivelUnreal[nivel], v => DaLista(Unreal, v));
        }
        return saida;
    }

    /// <returns>quantas opções mudaram</returns>
    public int Aplicar(int nivel)
    {
        var mudam = Comparar(nivel).Where(o => o.Muda).ToList();
        if (mudam.Count == 0) return 0;

        // O primeiro valor visto é o que vale: é o de antes de o Folga mexer.
        var originais = Originais();
        foreach (var o in mudam) originais.TryAdd($"{o.Secao}|{o.Chave}", o.Atual);
        Directory.CreateDirectory(Path.GetDirectoryName(_copia)!);
        if (!Config.PodeGravar(_copia)) throw new UnauthorizedAccessException("A pasta de cópias é um link.");
        File.WriteAllText(_copia, JsonSerializer.Serialize(originais));

        Gravar(mudam.ToDictionary(o => (o.Secao, o.Chave), o => o.Novo));
        return mudam.Count;
    }

    public void Desfazer()
    {
        if (!PodeDesfazer) return;
        Gravar(Originais().Select(p => (Partes: p.Key.Split('|', 2), p.Value))
                          .ToDictionary(p => (p.Partes[0], p.Partes[1]), p => p.Value));
        File.Delete(_copia);
    }

    private Dictionary<string, string> Originais() =>
        File.Exists(_copia) ? JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(_copia)) ?? [] : [];

    private static Dictionary<(string, string), string> Ler(IEnumerable<string> linhas)
    {
        var valores = new Dictionary<(string, string), string>();
        string secao = "";
        foreach (var l in linhas)
        {
            string t = l.Trim();
            if (t.StartsWith('[') && t.EndsWith(']')) secao = t[1..^1];
            else if (t.IndexOf('=') is > 0 and var i) valores[(secao, t[..i].Trim())] = t[(i + 1)..].Trim();
        }
        return valores;
    }

    private void Gravar(Dictionary<(string, string), string> novos)
    {
        if (Motor == MotorDeJogo.Unity)
        {
            RegistroDoUnity.Gravar(Arquivo, novos.ToDictionary(p => p.Key.Item2, p => p.Value));
            return;
        }
        if (!Config.PodeGravar(Arquivo)) throw new UnauthorizedAccessException("O arquivo de opções é um link.");
        if (new FileInfo(Arquivo).IsReadOnly) throw new UnauthorizedAccessException("O arquivo de opções está como somente leitura.");

        // Mantém a codificação e o fim de linha do jogo.
        string texto;
        Encoding codificacao;
        using (var leitor = new StreamReader(Arquivo, new UTF8Encoding(false), detectEncodingFromByteOrderMarks: true))
        {
            texto = leitor.ReadToEnd();
            codificacao = leitor.CurrentEncoding;
        }
        var linhas = texto.Split('\n');
        string secao = "";
        for (int i = 0; i < linhas.Length; i++)
        {
            string fim = linhas[i].EndsWith('\r') ? "\r" : "";
            string t = linhas[i].Trim();
            if (t.StartsWith('[') && t.EndsWith(']')) secao = t[1..^1];
            else if (t.IndexOf('=') is > 0 and var igual && novos.TryGetValue((secao, t[..igual].Trim()), out var valor))
                linhas[i] = t[..(igual + 1)] + valor + fim;
        }
        string temporario = Arquivo + ".folga";
        File.WriteAllText(temporario, string.Join('\n', linhas), codificacao);
        File.Move(temporario, Arquivo, overwrite: true);
    }

    /// <summary>Nome do processo do jogo (ou do cliente dele) que está aberto, ou null.</summary>
    public static string? Aberto(Jogo jogo)
    {
        var nomes = Jogos.Executaveis(jogo).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var p in Process.GetProcesses())
            using (p)
                if (nomes.Contains(p.ProcessName)) return p.ProcessName;
        return null;
    }
}

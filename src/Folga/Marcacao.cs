using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;

namespace Folga;

internal static partial class Marcacao
{
    public static StackPanel Montar(string texto)
    {
        var pai = new StackPanel();
        var linhas = texto.ReplaceLineEndings("\n").Split('\n');
        for (int i = 0; i < linhas.Length; i++)
        {
            string linha = linhas[i].Trim();
            if (linha.Length == 0) continue;
            if (linha.StartsWith('|'))
            {
                var tabela = new List<string[]>();
                for (; i < linhas.Length && linhas[i].Trim().StartsWith('|'); i++)
                {
                    var celulas = linhas[i].Trim().Trim('|').Split('|').Select(c => c.Trim()).ToArray();
                    if (!celulas.All(c => c.Length > 0 && c.All(x => x is '-' or ':' or ' '))) tabela.Add(celulas);
                }
                i--;
                if (tabela.Count > 0) pai.Children.Add(Tabela(tabela));
                continue;
            }

            bool titulo = linha.StartsWith('#');
            bool item = linha.StartsWith("- ") || linha.StartsWith("* ");
            string conteudo = titulo ? linha.TrimStart('#', ' ') : item ? "•  " + linha[2..] : linha.TrimStart('>', ' ');
            var bloco = Paragrafo(conteudo);
            bloco.Margin = new Thickness(item ? 8 : 0, titulo ? 10 : 3, 0, 3);
            if (titulo) (bloco.FontSize, bloco.FontWeight) = (15, FontWeights.SemiBold);
            pai.Children.Add(bloco);
        }
        return pai;
    }

    private static TextBlock Paragrafo(string texto)
    {
        var bloco = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 13 };
        var partes = Negrito().Split(texto);
        for (int i = 0; i < partes.Length; i++)
        {
            string parte = partes[i].Replace("`", "");
            if (parte.Length == 0) continue;
            bloco.Inlines.Add(i % 2 == 1 ? new Run(parte) { FontWeight = FontWeights.SemiBold } : new Run(parte));
        }
        return bloco;
    }

    private static Grid Tabela(List<string[]> linhas)
    {
        var grade = new Grid { Margin = new Thickness(0, 8, 0, 8) };
        int colunas = linhas.Max(l => l.Length);
        for (int c = 0; c < colunas; c++)
            grade.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = c == 0 && colunas > 2 ? GridLength.Auto : new GridLength(1, GridUnitType.Star),
            });
        for (int l = 0; l < linhas.Count; l++)
        {
            grade.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var risco = new Border { BorderBrush = Pecas.Cor("Line"), BorderThickness = new Thickness(0, 0, 0, 1) };
            Grid.SetRow(risco, l);
            Grid.SetColumnSpan(risco, colunas);
            grade.Children.Add(risco);
            for (int c = 0; c < linhas[l].Length; c++)
            {
                var celula = Paragrafo(linhas[l][c]);
                celula.Margin = new Thickness(0, 6, 14, 6);
                if (l == 0) (celula.FontSize, celula.Foreground) = (12, Pecas.Cor("Muted"));
                Grid.SetRow(celula, l);
                Grid.SetColumn(celula, c);
                grade.Children.Add(celula);
            }
        }
        return grade;
    }

    [GeneratedRegex(@"\*\*(.+?)\*\*")]
    private static partial Regex Negrito();
}

using System.Runtime.CompilerServices;
using System.Xml.Linq;

namespace Folga.Tests;

public class BarraLateralTests
{
    [Fact]
    public void TodasAsAbasDisputamAMesmaEscolha()
    {
        var xaml = XDocument.Load(Path.Combine(Raiz(), "src", "Folga", "MainWindow.xaml"));
        XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
        var abas = xaml.Descendants()
            .Where(e => e.Name.LocalName == "RadioButton" && ((string?)e.Attribute(x + "Name"))?.StartsWith("Aba") == true)
            .ToList();

        Assert.Equal(13, abas.Count);
        Assert.All(abas, a => Assert.Equal("Abas", (string?)a.Attribute("GroupName")));
    }

    private static string Raiz([CallerFilePath] string arquivo = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(arquivo)!, "..", ".."));
}

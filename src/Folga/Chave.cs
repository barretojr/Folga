using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;

namespace Folga;

/// <summary>
/// Caixa de marcar cujo Click também acontece quando o leitor de tela a alterna. No CheckBox comum só a marca muda,
/// e quem salva no Click não fica sabendo.
/// </summary>
public sealed class Chave : CheckBox
{
    // Sem isto o estilo de CheckBox do tema não vale para a classe filha.
    public Chave() => SetResourceReference(StyleProperty, typeof(CheckBox));

    protected override AutomationPeer OnCreateAutomationPeer() => new Par(this);

    private sealed class Par(Chave dona) : CheckBoxAutomationPeer(dona), IToggleProvider
    {
        void IToggleProvider.Toggle()
        {
            if (!IsEnabled()) throw new ElementNotEnabledException();
            dona.OnClick();
        }
    }
}

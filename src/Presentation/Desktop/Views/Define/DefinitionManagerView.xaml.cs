using System.Windows.Controls;
using System.Windows.Input;

namespace Structural.Hosts.Desktop;

internal sealed partial class DefinitionManagerView : UserControl
{
    public DefinitionManagerView() => InitializeComponent();

    private void Modify()
    {
        if (DataContext is DefinitionManagerViewModel model && model.ModifyCommand.CanExecute(null)) model.ModifyCommand.Execute(null);
    }

    private void ListDoubleClick(object sender, MouseButtonEventArgs e) => Modify();

    private void ListKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        Modify();
        e.Handled = true;
    }
}

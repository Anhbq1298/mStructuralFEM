using System.Windows;

namespace Structural.Hosts.Desktop;

/// <summary>Asks what to do with unsaved changes. Closing it in any other way keeps the document open.</summary>
internal sealed partial class UnsavedWindow : Window
{
    public UnsavedWindow(Window owner, string name)
    {
        Resources = owner.Resources;
        InitializeComponent();
        Owner = owner;
        Question.Text = $"Save the changes to {name}?";
    }

    public UnsavedChoice Choice { get; private set; } = UnsavedChoice.Cancel;

    private void SaveClick(object sender, RoutedEventArgs e) => End(UnsavedChoice.Save);

    private void DiscardClick(object sender, RoutedEventArgs e) => End(UnsavedChoice.Discard);

    private void End(UnsavedChoice choice)
    {
        Choice = choice;
        Close();
    }
}

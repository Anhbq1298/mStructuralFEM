using System.Windows;
using System.Windows.Automation;
using System.Windows.Input;

namespace Structural.Hosts.Desktop;

/// <summary>Text to read and copy. Esc closes it.</summary>
internal sealed partial class ReportWindow : Window
{
    public ReportWindow(Window owner, string title, string text)
    {
        Resources = owner.Resources;
        InitializeComponent();
        Owner = owner;
        Title = title;
        Body.Text = text;
        AutomationProperties.SetName(Body, title);
        Loaded += (_, _) => Body.Focus();
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) Close();
        };
    }
}

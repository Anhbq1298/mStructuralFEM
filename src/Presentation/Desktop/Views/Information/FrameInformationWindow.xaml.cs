using System.Windows;

namespace Structural.Hosts.Desktop;

internal sealed partial class FrameInformationWindow : Window
{
    public FrameInformationWindow(Window owner, FrameInformationViewModel frame)
    {
        DataContext = frame;
        InitializeComponent();
        Resources.MergedDictionaries.Add(owner.Resources);
        Owner = owner;
        EditKey.Visibility = frame.IsEditable ? Visibility.Visible : Visibility.Collapsed;
        if (UiTestHarness.FileName is { } file && file.Contains("BeamInfo"))
        {
            ContentRendered += (_, _) =>
            {
                UiTestHarness.CaptureWindow(this, file);
                Close();
            };
        }
    }

    private void EditClick(object sender, RoutedEventArgs e) => DialogResult = true;
}

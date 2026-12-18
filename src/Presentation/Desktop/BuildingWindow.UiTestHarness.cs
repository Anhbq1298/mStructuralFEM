using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Structural.Hosts.Desktop;

public sealed partial class BuildingWindow
{
    public async Task Capture(string file)
    {
        await Task.Delay(350);
        if (study.Result.Modes.Length > 1)
        {
            modes.Focus();
            modes.SelectedIndex = 1;
            await Task.Delay(150);
            modes.SelectedIndex = 0;
            await Task.Delay(250);
        }
        if (file.Contains("Members"))
        {
            memberTab.IsSelected = true;
            await Task.Delay(180);
            groups.Focus();
            groups.SelectedIndex = 2;
            await Task.Delay(120);
            groups.SelectedIndex = file.Contains("Wall") ? 7 : file.Contains("Floor") ? 6 : 0;
            groups.ScrollIntoView(groups.SelectedItem);
            await Task.Delay(300);
        }
        UiTestHarness.CaptureWindow(this, file);
    }

}

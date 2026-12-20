using System.IO;
using Wpf.Ui.Appearance;

namespace Structural.Hosts.Desktop;

/// <summary>Remembers the theme between sessions. The capture harness sets it by file name and stores nothing.</summary>
internal static class ThemePreference
{
    /// <summary>Where the program keeps settings and recovery copies of this user.</summary>
    public static string Folder { get; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "mStructural.Native");
    private static string Flag => Path.Combine(Folder, "dark");

    private static string Setting => Path.Combine(Folder, "theme");
    private static System.Windows.ResourceDictionary? palette;
    public static string Mode { get; private set; } = Initial();
    public static bool Dark { get; private set; }

    private static string Initial()
    {
        if (UiTestHarness.Active) return UiTestHarness.Dark ? "Dark" : "Light";
        if (File.Exists(Setting))
        {
            var mode = File.ReadAllText(Setting);
            if (mode is "Light" or "Dark" or "System") return mode;
        }
        return File.Exists(Flag) ? "Dark" : "System";
    }

    public static void Apply()
    {
        Dark = Mode == "Dark" || Mode == "System" &&
            Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1) is 0;
        var theme = Dark ? ApplicationTheme.Dark : ApplicationTheme.Light;
        ApplicationThemeManager.Apply(theme, Wpf.Ui.Controls.WindowBackdropType.None, false);
        var app = System.Windows.Application.Current;
        var resources = app.Resources.MergedDictionaries;
        var next = new System.Windows.ResourceDictionary
        {
            Source = new Uri($"pack://application:,,,/mStructural.Desktop;component/Themes/{(Dark ? "Dark" : "Light")}.xaml")
        };
        if (palette == null) resources.Add(next);
        else resources[resources.IndexOf(palette)] = next;
        palette = next;
        var accent = (System.Windows.Media.SolidColorBrush)next["FocusLine"];
        ApplicationAccentColorManager.Apply(accent.Color, theme, false, false);
        foreach (System.Windows.Window window in app.Windows)
        {
            if (window is PhysicalEditor editor) editor.ConfigurePalette(Dark);
            if (window is BuildingWindow building) building.RefreshPalette();
        }
    }

    public static void Change(string mode)
    {
        Mode = mode;
        Apply();
        if (UiTestHarness.Active) return;
        Directory.CreateDirectory(Folder);
        File.WriteAllText(Setting, mode);
    }
}

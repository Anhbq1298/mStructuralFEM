using System.IO;
using Wpf.Ui.Appearance;

namespace Structural.Hosts.Desktop;

/// <summary>Remembers the theme between sessions. The capture harness sets it by file name and stores nothing.</summary>
internal static class ThemePreference
{
    /// <summary>Where the program keeps settings and recovery copies of this user.</summary>
    public static string Folder { get; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "mStructural.Native");
    private static string Flag => Path.Combine(Folder, "dark");

    public static bool Dark { get; private set; } = UiTestHarness.Active ? UiTestHarness.Dark : File.Exists(Flag);

    public static void Apply() => ApplicationThemeManager.Apply(Dark ? ApplicationTheme.Dark : ApplicationTheme.Light);

    public static void Change(bool dark)
    {
        Dark = dark;
        Apply();
        if (UiTestHarness.Active) return;
        Directory.CreateDirectory(Folder);
        if (dark) File.WriteAllText(Flag, "1");
        else File.Delete(Flag);
    }
}

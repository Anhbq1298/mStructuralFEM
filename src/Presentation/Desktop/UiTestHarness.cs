using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Structural.Hosts.Desktop;

internal static class UiTestHarness
{
    internal static string? FileName { get; } = Environment.GetEnvironmentVariable("MSTRUCT_CAPTURE");
    internal static bool Active => FileName != null;
    internal static bool Dark => FileName?.Contains("Dark") == true;
    internal static string? StudyPath => Environment.GetEnvironmentVariable("MSTRUCT_STUDY");

    internal static void CaptureWindow(Window window, string file)
    {
        var dpi = VisualTreeHelper.GetDpi(window);
        var bitmap = new RenderTargetBitmap((int)Math.Ceiling(window.ActualWidth * dpi.DpiScaleX),
            (int)Math.Ceiling(window.ActualHeight * dpi.DpiScaleY), dpi.PixelsPerInchX, dpi.PixelsPerInchY,
            PixelFormats.Pbgra32);
        bitmap.Render(window);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(file);
        encoder.Save(stream);
    }
}

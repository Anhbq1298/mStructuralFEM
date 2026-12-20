using Structural.Analysis.AnalysisCases;
using Structural.Application.Interop;
using Structural.Application.Queries;
using Structural.Application.Sessions;
using Structural.Core.Domain;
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

    /// <summary>Runs the exercise named by the capture file, then closes. Any failure sets the exit code.</summary>
    internal static void Start(System.Windows.Application app, string file, IBuildingSolver solver)
    {
        string sample = Path.Combine(AppContext.BaseDirectory, "ThreeStory.e2k");
        if (file.Contains("Building"))
        {
            var study = new StudyQuery(new BuildingReader(), solver).Read(StudyPath ?? sample,
                model => CaseFactory.Study(model, 6, file.Contains("Mass") ? Tangent.StoryMass : Tangent.Elastic));
            var results = new BuildingWindow(study, Path.GetFileName(StudyPath ?? sample));
            Run(results, () => results.Capture(file));
            return;
        }
        var model = file.Contains("Blank") ? BlankModel.Create() : file.Contains("Truss") ? TrussModel.Example()
            : ModelFiles.Read(file.Contains("EditorSource") ? StudyPath ?? throw new InvalidDataException("Missing capture input.") : sample);
        var editor = new PhysicalEditor(new(new Session(model) { LockAfterAnalysis = true }, file.Contains("Truss") ? "Space truss" : "ThreeStory.e2k"), solver);
        EditorExercise exercise = file.Contains("Blank") ? new BlankExercise(editor, file) : file.Contains("Truss") ? new TrussExercise(editor, file)
            : file.Contains("Exchange") ? new ExchangeExercise(editor, file) : file.Contains("Forms") ? new FormsExercise(editor, file)
            : file.Contains("Tables") ? new TablesExercise(editor, file) : file.Contains("Mesh") ? new MeshExercise(editor, file) : file.Contains("EditorSource") ? new SourceExercise(editor, file) : new SampleExercise(editor, file);
        Run(editor, exercise.Run);

        void Run(Window window, Func<Task> exercise)
        {
            app.MainWindow = window;
            window.Loaded += async (_, _) =>
            {
                try
                {
                    await exercise();
                    window.Close();
                }
                catch (Exception ex)
                {
                    Console.Error.WriteLine(ex);
                    app.Shutdown(1);
                }
            };
            window.Show();
        }
    }

    internal static void CaptureWindow(Window window, string file)
    {
        var dpi = VisualTreeHelper.GetDpi(window);
        // Additional raster scales exercise vector output without changing Windows display settings.
        double scale = file.Contains("Dpi144") ? 1.5 : file.Contains("Dpi192") ? 2 : 0;
        double x = scale > 0 ? scale : dpi.DpiScaleX;
        double y = scale > 0 ? scale : dpi.DpiScaleY;
        var bitmap = new RenderTargetBitmap((int)Math.Ceiling(window.ActualWidth * x),
            (int)Math.Ceiling(window.ActualHeight * y), 96 * x, 96 * y,
            PixelFormats.Pbgra32);
        bitmap.Render(window);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(file);
        encoder.Save(stream);
    }
}

using Structural.Application.Commands;
using Structural.Core.Domain;
using System.Windows;
using System.Windows.Controls;
using System.IO;

namespace Structural.Hosts.Desktop;

public sealed partial class PhysicalEditor
{
    /// <summary>Solves the truss example, edits its area through the shared editor and checks the stress is unchanged.</summary>
    internal async Task ExerciseTruss(string file)
    {
        await Idle();
        double expected = -10000 * Math.Sqrt(22);
        async Task<double> Move()
        {
            analysis.SelectedIndex = 0;
            await RunAnalysis();
            var result = session.Output?.Study.Result ?? throw new InvalidOperationException(Status.Text);
            if (result.Store.Frames.Any(s => Math.Abs(s.P / expected - 1) > 1e-9 || s.M3 != 0)) throw new InvalidOperationException("Wrong bar force.");
            return result.U[^4];
        }
        double first = await Move();
        await Idle();
        UiTestHarness.CaptureWindow(this, file);
        session.Unlock();
        var section = (GeneralSection)session.Document.Definitions.FrameSections.Single();
        if (await Submit([new DefineFrameSection(section with { Area = 2 * section.Area })]) is { } error) throw new InvalidOperationException(error);
        await Idle();
        double second = await Move();
        if (Math.Abs(2 * second / first - 1) > 1e-9) throw new InvalidOperationException("The area edit was not used.");
    }
}

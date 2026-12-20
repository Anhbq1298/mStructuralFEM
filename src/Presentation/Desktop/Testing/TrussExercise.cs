using Structural.Application.Commands;
using Structural.Core.Domain;

namespace Structural.Hosts.Desktop;

/// <summary>Solves the truss example, edits its area through the shared editor and checks the stress is unchanged.</summary>
internal sealed class TrussExercise(PhysicalEditor window, string file) : EditorExercise(window, file)
{
    public override async Task Run()
    {
        await Idle();
        double expected = -10000 * Math.Sqrt(22);
        async Task<double> Move()
        {
            Editor.Analysis.Selected = "Gravity";
            await Editor.Analysis.Run();
            var result = Editor.Document.Session.Output?.Study.Result ?? throw new InvalidOperationException(Status);
            Require(result.Store.Frames.All(s => Math.Abs(s.P / expected - 1) <= 1e-9 && s.M3 == 0), "Wrong bar force.");
            return result.U[^4];
        }
        double first = await Move();
        await Idle();
        Capture();
        Editor.Document.Session.Unlock();
        var section = (GeneralSection)Model.Definitions.FrameSections.Single();
        var error = await Editor.Document.Submit([new DefineFrameSection(section with { Area = 2 * section.Area })]);
        Require(error == null, error ?? "");
        await Idle();
        double second = await Move();
        Require(Math.Abs(2 * second / first - 1) <= 1e-9, "The area edit was not used.");
    }
}

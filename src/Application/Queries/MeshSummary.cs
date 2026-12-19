using Structural.Analysis.Meshing;
using Structural.Core.Domain;
using System.Globalization;

namespace Structural.Application.Queries;

/// <summary>Meshes a model without solving it and describes the result.</summary>
public static class MeshSummary
{
    public static string Describe(PhysicalModel model, CancellationToken token = default)
    {
        var (building, report) = Meshing.Compile(model, token);
        var c = CultureInfo.InvariantCulture;
        if (report == null)
        {
            return string.Create(c, $"""
                The automatic mesh is off.

                Joints: {building.Nodes.Length}
                Frame elements: {building.Frames.Length}
                Triangles: {building.Panels.Length}
                """);
        }
        string shape = report.ShellElements == 0 ? "There are no shell elements." : string.Create(c, $"""
            Corner angles: {report.MinimumAngle:0.#} to {report.MaximumAngle:0.#} degrees
            Largest side ratio: {report.WorstAspect:0.##}
            Outside the shape target: {report.BelowTarget} ({100d * report.BelowTarget / report.ShellElements:0.#}%)
            """);
        string notes = report.Notes.IsEmpty ? "" : "\n\nNotes\n" + string.Join("\n", report.Notes);
        return string.Create(c, $"""
            Largest element size: {model.Definitions.Mesh!.MaximumSize:0.###} m

            Joints: {report.Nodes}
            Frame elements: {report.FrameElements}
            Shell elements: {report.ShellElements}

            {shape}
            """) + notes;
    }
}

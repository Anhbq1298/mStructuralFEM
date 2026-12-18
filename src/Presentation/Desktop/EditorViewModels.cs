using Structural.Analysis.Results;
using Structural.Application.Sessions;
using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using Structural.Hosts.Viewport;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Messaging;

namespace Structural.Hosts.Desktop;

internal sealed record ModelRow(StructuralObject Item, string Kind)
{
    public string Caption => $"{Item.Label}     {Kind}   ·   {Item.Story.Value}";
}

internal sealed class ModelExplorerViewModel(IMessenger messenger)
{
    public ModelRow[] Rows { get; private set; } = [];
    public void Select(ObjectId id) => messenger.Send(new SelectionChanged(id));

    public void Refresh(PhysicalModel model, CancellationToken token)
    {
        var points = model.Points.ToDictionary(p => p.Id);
        var rows = new List<ModelRow>();
        foreach (var frame in model.Frames)
        {
            token.ThrowIfCancellationRequested();
            rows.Add(new(frame, frame.Role(points).ToString()));
        }
        rows.AddRange(model.Areas.Select(a => new ModelRow(a, a is WallObject ? "Wall" : "Floor")));
        rows.AddRange(model.Points.Select(p => new ModelRow(p, "Point")));
        Rows = [.. rows];
    }

    public static IEnumerable<(string Title, IEnumerable<object> Items)> Branches(Structure model)
    {
        yield return ($"Joints   ({model.Joints.Length})", model.Joints.Cast<object>());
        yield return ($"Truss bars   ({model.Bars.Length})", model.Bars.Cast<object>());
    }
}

internal sealed partial class ResultsViewModel : ObservableObject
{
    public static string FormatTruss(Structure m, Result r)
    {
        return $"Free DOF residual   {r.MaxResidual:G3} N     |     Axial forces (N)    + tension\n" +
        string.Join("     ", m.Bars.Select((b, i) => $"B{b.Id}   {r.Axial[i]:G6}")) +
        "\nJoint       UX / UY / UZ (m)                         RX / RY / RZ reactions (N)\n" +
        string.Join("\n", m.Joints.Select((j, i) => $"{j.Id,-7} {string.Join("  ", r.Displacement.Skip(i * 3).Take(3).Select(x => x.ToString("G6"))),-42} {string.Join("  ", r.Reaction.Skip(i * 3).Take(3).Select(x => x.ToString("G6")))}"));
    }
    [ObservableProperty] private string summary = "No analysis for this revision";
    public void Refresh(VersionedStudy? output)
    {
        if (output == null)
        {
            Summary = "No analysis for this revision";
            return;
        }
        var result = output.Study.Result;
        const int vertical = 2;
        string period = result.Modes.Length == 0 ? "" : $"    ·    T1  {result.Modes.First().Period:F4} s";
        Summary = $"Base FZ  {result.Base[vertical] / 1000:N3} kN{period}    ·    Residual  {result.ResidualN:G3} N";
    }
}

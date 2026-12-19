using Structural.Analysis.Results;
using Structural.Application.Sessions;
using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using Structural.Hosts.Viewport;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Messaging;

namespace Structural.Hosts.Desktop;

internal sealed class ModelExplorerViewModel(IMessenger messenger)
{
    public IReadOnlyDictionary<ObjectId, double> Lengths { get; private set; } = new Dictionary<ObjectId, double>();

    public ModelRow[] Rows { get; private set; } = [];
    public void Select(ObjectId id) => messenger.Send(new SelectionChanged(id));

    public void Refresh(PhysicalModel model, CancellationToken token)
    {
        var points = model.Points.ToDictionary(p => p.Id);
        var rows = new List<ModelRow>();
        var lengths = new Dictionary<ObjectId, double>();
        foreach (var frame in model.Frames)
        {
            token.ThrowIfCancellationRequested();
            lengths.Add(frame.Id, frame.Length(points));
            rows.Add(new(frame, frame.Role(points).ToString()));
        }
        rows.AddRange(model.Areas.Select(a => new ModelRow(a, a is WallObject ? "Wall" : "Floor")));
        rows.AddRange(model.Points.Select(p => new ModelRow(p, "Point")));
        Lengths = lengths;
        Rows = [.. rows];
    }

    public static IEnumerable<(string Title, IEnumerable<object> Items)> Branches(Structure model)
    {
        yield return ($"Joints   ({model.Joints.Length})", model.Joints.Cast<object>());
        yield return ($"Truss bars   ({model.Bars.Length})", model.Bars.Cast<object>());
    }
}

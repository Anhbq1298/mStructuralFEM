using Structural.Application.Sessions;
using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Application.StructuralAPI;

public sealed class ResultQueries(Session session)
{
    public FrameForceResult FrameForce(ObjectId id, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        var (model, output) = session.CurrentStudy();
        if (!output.HasStaticStations || output.CaseName == null)
        {
            throw new NotSupportedException("Frame forces require a static or story P-Delta case.");
        }
        var frame = model.Frames.FirstOrDefault(f => f.Id == id)
            ?? throw new KeyNotFoundException($"Unknown frame ID {id}.");
        var owner = new MemberId(MemberFamily.Frame, frame.Label, frame.Story.Value);
        var stations = output.Study.Result.Store.Frames.Where(station =>
        {
            token.ThrowIfCancellationRequested();
            return station.Owner == owner;
        }).OrderBy(station => station.Station).ToImmutableArray();
        if (stations.IsEmpty)
        {
            throw new InvalidDataException($"No recovered stations for frame {frame.Label} on {frame.Story.Value}.");
        }
        return new(output.Version, output.CaseName, id, stations);
    }
}

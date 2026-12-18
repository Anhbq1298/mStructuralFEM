using Structural.Application.Commands;
using Structural.Application.Sessions;
using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Application.StructuralAPI;

public sealed class AreaObjects(Session session) : ObjectService<AreaObject>(session)
{
    protected override ImmutableArray<AreaObject> Items(PhysicalModel model) => model.Areas;

    public ImmutableArray<ObjectId> GetPoints(ObjectId id) => Get(id).Corners;
    public ShellSectionId GetProperty(ObjectId id) => Get(id).Section;

    public AreaAssignments GetAssignments(ObjectId id) => Get(id).Assignments;

    public void SetModifiers(ObjectId id, double membrane, double bending, CancellationToken token = default) =>
        Apply(new AssignShellModifiers(id, membrane, bending), token);

    public void SetProperty(ObjectId id, ShellSectionId section, CancellationToken token = default) =>
        Apply(new AssignShellSection(id, section), token);
}

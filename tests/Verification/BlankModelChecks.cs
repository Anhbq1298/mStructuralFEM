using Structural.Analysis.Meshing;
using Structural.Application.Commands;
using Structural.Application.Interop;
using Structural.Application.Sessions;
using Structural.Core.Domain;
using Xunit;

namespace Verification;

public sealed class BlankModelChecks
{
    [Fact]
    public void EmptyAndPartialDocumentsRoundTripWithoutDemoGeometry()
    {
        var model = BlankModel.Create(2, 3.5);
        Assert.Empty(model.Points);
        Assert.Empty(model.Frames);
        Assert.Empty(model.Areas);
        Assert.Null(model.Imported);
        Assert.Equal(new double[] { 0, 3.5, 7 }, model.Definitions.Stories.Select(s => s.Elevation));
        Assert.Throws<InvalidDataException>(() => Meshing.Build(model));
        var file = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.mstructural");
        try
        {
            NativeBuilding.SavePhysical(file, model);
            var session = new Session(NativeBuilding.ReadPhysical(file));
            Assert.Equal(SnapshotEncoding.PhysicalDigest(model), SnapshotEncoding.PhysicalDigest(session.Document));
            session.Execute(PlanDrawing.Create(session.Document, "Point", new("L01"), new(2, 5, 0)));
            NativeBuilding.SavePhysical(file, session.Document);
            var point = Assert.Single(NativeBuilding.ReadPhysical(file).Points);
            Assert.Equal(new V3(2, 5, 3.5), point.Position);
            Assert.Equal(Restraint.Free, point.Restraints);
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Fact]
    public void PlanDrawingReusesPhysicalJointsAndUndoesCompleteMembers()
    {
        var initial = BlankModel.Create();
        var session = new Session(initial);
        var story = new StoryId("Base");
        void Draw(string tool, V3 end) =>
            session.Execute(PlanDrawing.Create(session.Document, tool, story, default, end));
        Draw("Frame", new(4, 0, 0));
        var beam = session.Document;
        Assert.Equal(2, beam.Points.Length);
        Assert.Throws<InvalidDataException>(() => Draw("Frame", new(4, 0, 0)));
        Assert.Same(beam, session.Document);
        session.Undo();
        Assert.Same(initial, session.Document);
        session.Redo();
        Draw("Column", default);
        Assert.Equal(3, session.Document.Points.Length);
        Draw("Wall", new(4, 0, 0));
        Draw("Floor", new(4, 3, 0));
        Assert.Equal(6, session.Document.Points.Length);
        Assert.Equal(2, session.Document.Areas.Length);
        var mesh = Meshing.Build(session.Document);
        Assert.Equal(2, mesh.Frames.Length);
        Assert.Equal(4, mesh.Panels.Length);
        Assert.Throws<InvalidDataException>(() => PlanDrawing.Create(session.Document, "Wall",
            new("L03"), default, new(1, 0, 0)));
        Assert.Throws<InvalidDataException>(() => Draw("Floor", new(0, 3, 0)));
    }
}

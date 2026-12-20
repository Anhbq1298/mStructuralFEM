using Structural.Application.Commands;
using Structural.Application.Interop;
using Structural.Application.Sessions;
using Structural.Core.Domain;
using Xunit;

namespace Verification;

// The stored files were written before the object hierarchy was replaced (ADR-012).
public sealed class PhysicalV2Files
{
    private static string Stored(string name) =>
        Path.Combine(AppContext.BaseDirectory, "PhysicalV2", name + ".mstructural");

    [Theory]
    [InlineData("Blank")]
    [InlineData("Assigned")]
    [InlineData("Imported")]
    public void StoredFilesReopenAndSaveByteForByte(string name)
    {
        var copy = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.mstructural");
        try
        {
            NativeBuilding.SavePhysical(copy, NativeBuilding.ReadPhysical(Stored(name)));
            Assert.Equal(File.ReadAllBytes(Stored(name)), File.ReadAllBytes(copy));
        }
        finally
        {
            File.Delete(copy);
        }
    }

    [Fact]
    public void StoredAreasKeepTheirRolesAndAssignments()
    {
        var areas = NativeBuilding.ReadPhysical(Stored("Assigned")).Areas;
        Assert.Equal([AreaRole.Floor, AreaRole.Wall, AreaRole.Wall], areas.Select(a => a.Role));
        Assert.Equal(new AreaAssignments(0.5, 0.25, "D1", null, null), areas[0].Assignments);
        Assert.Equal("Slabs", Assert.Single(areas[0].Groups));
        Assert.Equal(77, areas[0].SourceLine);
        Assert.Equal(new AreaAssignments(0.7, 1, null, "P1", "S1"), areas[1].Assignments);
    }

    [Fact]
    public void RoleMustMatchTheCommandAndItsAssignments()
    {
        var model = NativeBuilding.ReadPhysical(Stored("Assigned"));
        var wall = model.Areas[1];
        var session = new Session(model with { Areas = [model.Areas[0]] });
        var error = Assert.Throws<InvalidDataException>(() => session.Execute(new DrawFloor(wall)));
        Assert.Contains("requires the Floor role", error.Message);
        session.Execute(new DrawWall(wall));
        Assert.Equal(2, session.Document.Areas.Length);
        var invalid = model with { Areas = [model.Areas[0], wall with { Diaphragm = "D1" }] };
        Assert.Contains(invalid.Validate().Diagnostics, d => d.Code == "MS1202" && d.ObjectRef.Id == wall.Id);
    }
}

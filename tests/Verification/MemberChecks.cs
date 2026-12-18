using Structural.Application.Interop;
using Structural.Core.Domain;
using Xunit;
public class MemberChecks
{
    static readonly Elastic Concrete = new(30e9, .2, 24000);
    static Building Demo() => BuildingText.Parse(File.ReadLines(Path.Combine(AppContext.BaseDirectory, "ThreeStory.e2k")));
    [Fact]
    public void CountsPhysicalWallsOnce()
    {
        var b = Demo();
        var rows = MemberCatalog.Classify(b);
        Assert.Equal(12, rows.Count(x => x.Role == MemberRole.Column));
        Assert.Equal(12, rows.Count(x => x.Role == MemberRole.Beam));
        Assert.Equal(3, rows.Count(x => x.Role == MemberRole.Wall));
        Assert.Equal(6, rows.Where(x => x.Role == MemberRole.Wall).Sum(x => x.Elements));
        Assert.All(rows, x => Assert.Equal("Verified", x.Validation));
    }
    [Fact]
    public void BraceFromImportedLine()
    {
        var lines = File.ReadLines(Path.Combine(AppContext.BaseDirectory, "ThreeStory.e2k")).Concat(["  LINE X BRACE P0 P1 1", "  LINEASSIGN X L1 SECTION Col"]);
        var b = BuildingText.Parse(lines);
        var brace = Assert.Single(MemberCatalog.Classify(b).Where(x => x.Role == MemberRole.Brace));
        Assert.Equal("Verified", brace.Validation);
        Assert.Equal("Inclined", brace.Orientation);
    }
    [Fact]
    public void FloorAndSlopingPanel()
    {
        var b = new Building([new("1", "A", new(0, 0, 0)), new("2", "A", new(0, 2, 0)), new("3", "A", new(1, 0, 0)), new("4", "B", new(1, 0, 2))], [], [new("F", 0, 1, 2, Concrete, .2), new("S", 0, 1, 3, Concrete, .2)]);
        var rows = MemberCatalog.Classify(b);
        Assert.Equal(MemberRole.Floor, rows[0].Role);
        Assert.Equal(MemberRole.Review, rows[1].Role);
    }
    [Fact]
    public void ConflictsAreVisibleAndDuplicateLinksFail()
    {
        var b = Demo(); int i = b.Members.IndexOf(b.Members.First(x => x.Type == "WALL")); var wall = b.Members[i];
        var bad = b with { Members = b.Members.SetItem(i, wall with { Type = "FLOOR" }) };
        Assert.Equal(MemberRole.Review, MemberCatalog.Classify(bad)[i].Role);
        Assert.Throws<InvalidDataException>(() => MemberCatalog.Classify(b with { Members = b.Members.Add(wall) }));
    }
}

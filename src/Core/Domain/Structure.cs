using System.Collections.Immutable;
namespace Structural.Core.Domain;

public record Joint(int Id, double X, double Y, double Z, bool UX = false, bool UY = false, bool UZ = false, double Fx = 0, double Fy = 0, double Fz = 0);
public record Bar(int Id, int I, int J, double Area = 0.002, double E = 200e9);
public record Structure(ImmutableArray<Joint> Joints, ImmutableArray<Bar> Bars)
{
    public static Structure Empty => new([], []);
    public static Structure Sample => new([
    new(1,0,0,0,true,true,true),new(2,6,0,0,true,true,true),
 new(3,6,4,0,true,true,true),new(4,0,4,0,true,true,true),
 new(5,3,2,3,Fz:-120000)],
    [new(1, 1, 5), new(2, 2, 5), new(3, 3, 5), new(4, 4, 5)]);
    public void Check()
    {
        if (Joints.IsDefault || Bars.IsDefault || Joints.Any(j => j is null) || Bars.Any(b => b is null)) throw new InvalidDataException("Missing objects.");
        var map = Joints.ToDictionary(j => j.Id);
        var ids = new HashSet<int>();
        var pairs = new HashSet<(int, int)>();
        foreach (var j in Joints)
            if (j.Id <= 0 || !new[] { j.X, j.Y, j.Z, j.Fx, j.Fy, j.Fz }.All(double.IsFinite)) throw new InvalidDataException($"Invalid joint {j.Id}");
        foreach (var b in Bars)
        {
            if (b.Id <= 0 || !ids.Add(b.Id) || !pairs.Add((Math.Min(b.I, b.J), Math.Max(b.I, b.J))) ||
            !map.TryGetValue(b.I, out var i) || !map.TryGetValue(b.J, out var j) || (i.X, i.Y, i.Z) == (j.X, j.Y, j.Z) ||
            !(b.Area > 0 && b.E > 0 && double.IsFinite(b.Area * b.E))) throw new InvalidDataException($"Invalid or duplicate bar {b.Id}. Check joints, length, E and area.");
        }
    }
}

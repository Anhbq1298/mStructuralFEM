using Structural.Analysis.AnalysisCases;
using Structural.Application.Interop;
using Structural.Application.Sessions;
using Structural.Core.Domain;
using Structural.Core.Numerics;
using Xunit;
public class Checks
{
    static Structure Bar => new([new(1, 0, 0, 0, true, true, true), new(2, 2, 0, 0, false, true, true, 10000)], [new(1, 1, 2)]);
    [Fact]
    public void Axial()
    {
        var r = new Truss().Solve(Bar);
        Assert.Equal(0.00005, r.Displacement[3], 12);
        Assert.Equal(-10000, r.Reaction[0], 8);
        Assert.Equal(10000, r.Axial.Single(), 8);
    }
    [Fact]
    public void Space()
    {
        var r = new Truss().Solve(Structure.Sample);
        Assert.All(r.Axial, x => Assert.Equal(-10000 * Math.Sqrt(22), x, 7));
        Assert.Equal(-120000 * Math.Pow(22, 1.5) / (36 * 4e8), r.Displacement[14], 12);
        Assert.Equal(120000, r.Reaction.Where((_, i) => i % 3 == 2).Sum(), 7);
    }
    [Fact]
    public void Plane()
    {
        var m = new Structure([new(1, 0, 0, 0, true, true, true), new(2, 2, 0, 0, true, true, true), new(3, 1, 0, 1, UY: true, Fz: -1000)], [new(1, 1, 3), new(2, 2, 3)]);
        Assert.All(new Truss().Solve(m).Axial, v => Assert.Equal(-1000 / Math.Sqrt(2), v, 9));
    }
    [Fact]
    public void Reuse()
    {
        var a = new Sparse(2); a.Add(0, 0, 2); a.Add(1, 0, -1); a.Add(1, 1, 1);
        var l = a.Factorize(); Assert.Equal(new double[] { 1, 2 }, l.Solve([0, 1])); Assert.Equal(new double[] { 2, 2 }, l.Solve([2, 0]));
    }
    [Fact] public void Mechanism() => Assert.Throws<ArithmeticException>(() => new Truss().Solve(Bar with { Joints = Bar.Joints.SetItem(1, new(2, 2, 0, 0)) }));
    [Fact] public void Cancellation() => Assert.Throws<OperationCanceledException>(() => new Truss().Solve(Bar, new(true)));
    [Fact]
    public async Task History()
    {
        var w = new Workspace(new Truss()); await w.Run(default); Assert.NotNull(w.Output);
        w.Edit(Bar); Assert.Null(w.Output); w.Undo(); Assert.Equal(4, w.Model.Bars.Length); w.Redo(); Assert.Single(w.Model.Bars);
        Assert.Throws<InvalidDataException>(() => w.Edit(Bar with { Bars = [new(1, 1, 3)] }));
    }
    [Fact]
    public void Files()
    {
        var p = Path.GetTempFileName();
        try
        {
            ProjectFile.Save(p, Bar); ProjectFile.Save(p, Structure.Sample);
            Assert.Equal(4, ProjectFile.Read(p).Bars.Length); Assert.Single(ProjectFile.Read(p + ".bak").Bars);
            File.WriteAllText(p, File.ReadAllText(p).Replace("120000", "120001"));
            Assert.Throws<InvalidDataException>(() => ProjectFile.Read(p));
        }
        finally { File.Delete(p); File.Delete(p + ".bak"); }
    }
}

using Structural.Analysis.AnalysisCases;
using Structural.Core.Domain;
using Xunit;
using Xunit.Abstractions;
using System.Diagnostics;
public class Chains(ITestOutputHelper output)
{
    [Theory]
    [InlineData(1000)]
    [InlineData(10000)]
    [InlineData(50000)]
    [InlineData(100000)]
    public void Series(int n)
    {
        var m = new Structure([.. Enumerable.Range(0, n + 1).Select(i => new Joint(i + 1, i, 0, 0, i == 0, true, true, Fx: i == n ? 1000 : 0))], [.. Enumerable.Range(1, n).Select(i => new Bar(i, i, i + 1))]);
        long before = GC.GetAllocatedBytesForCurrentThread();
        var watch = Stopwatch.StartNew();
        var r = new Truss().Solve(m);
        watch.Stop();
        output.WriteLine($"N={n} time={watch.Elapsed.TotalMilliseconds:F2}ms allocated={GC.GetAllocatedBytesForCurrentThread() - before}B residual={r.MaxResidual:G4}N");
        Assert.InRange(Math.Abs(r.Displacement[3 * n] / (n * 1000 / 4e8) - 1), 0, 1e-6);
        Assert.InRange(Math.Abs(r.Reaction[0] + 1000), 0, 1e-3);
    }
    [Fact]
    public void ObliqueCoupling()
    {
        var m = new Structure([new(1, 0, 0, 0, true, true, true), new(2, 0, 0, 2, true, true, true), new(3, 2, 0, 0, UY: true, Fz: -5000)], [new(1, 1, 3), new(2, 3, 2)]);
        var r = new Truss().Solve(m);
        Assert.Equal(-5000, r.Axial[0], 8);
        Assert.Equal(5000 * Math.Sqrt(2), r.Axial[1], 8);
    }
}

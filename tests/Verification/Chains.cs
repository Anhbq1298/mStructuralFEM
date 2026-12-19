using Structural.Analysis.AnalysisCases;
using Structural.Core.Domain;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

public class Chains(ITestOutputHelper output)
{
    [Theory]
    [InlineData(1000)]
    [InlineData(10000)]
    [InlineData(50000)]
    [InlineData(100000)]
    public void Series(int n)
    {
        const double area = 0.002;
        var steel = new Elastic(200e9, 0.3, 0);
        var model = new Building([.. Enumerable.Range(0, n + 1).Select(i => new FloorNode($"{i}", "Base", new(i, 0, 0), i == 0 ? 0b111111 : 0b111110))],
            [.. Enumerable.Range(0, n).Select(i => new Frame($"{i}", i, i + 1, steel, area, 1) { Behavior = FrameBehavior.Truss })], []);
        long before = GC.GetAllocatedBytesForCurrentThread();
        var watch = Stopwatch.StartNew();
        var r = new BuildingAnalysis().Solve(model, new AnalysisRequest(Loads: [new(n, Fx: 1000)]));
        watch.Stop();
        output.WriteLine($"N={n} time={watch.Elapsed.TotalMilliseconds:F2}ms allocated={GC.GetAllocatedBytesForCurrentThread() - before}B residual={r.ResidualN:G4}N");
        Assert.InRange(Math.Abs(r.U[6 * n] / (n * 1000 / 4e8) - 1), 0, 1e-6);
        Assert.InRange(Math.Abs(r.Reactions[0] + 1000), 0, 1e-3);
    }
}

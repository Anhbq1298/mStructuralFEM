using Structural.Analysis.AnalysisCases;
using Structural.Analysis.Elements;
using Structural.Application.Interop;
using Structural.Application.Queries;
using Structural.Core.Domain;
using Structural.Core.Numerics;
using Xunit;
public class NativeFiles
{
    [Fact]
    public void StandaloneSnapshotRoundTrip()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".mstructural");
        try
        {
            var source = BuildingText.Parse(File.ReadLines(Path.Combine(AppContext.BaseDirectory, "ThreeStory.e2k")));
            NativeBuilding.Save(path, source);
            var study = new BuildingStudy(new BuildingAnalysis()).Read(path, false, 3);
            Assert.Equal(3, MemberCatalog.Classify(study.Model).Count(m => m.Role == MemberRole.Wall));
            var expected = new BuildingAnalysis().Solve(source, 3);
            Assert.Equal(expected.Reactions.ToArray(), study.Result.Reactions.ToArray());
            Assert.Equal(expected.Modes.Select(m => m.Period), study.Result.Modes.Select(m => m.Period));
            NativeBuilding.Save(path, source);
            Assert.Equal(source.Nodes.ToArray(), NativeBuilding.Read(path + ".bak").Nodes.ToArray());
            File.WriteAllText(path, File.ReadAllText(path).Replace("Roof", "RoofChanged"));
            Assert.Throws<InvalidDataException>(() => NativeBuilding.Read(path));
            Assert.Throws<InvalidDataException>(() => NativeBuilding.Save(path, source with { Frames = [source.Frames[0] with { I = -1 }] }));
        }
        finally { File.Delete(path); File.Delete(path + ".bak"); }
    }
    [Fact]
    public void FillAndCancellation()
    {
        var k = new Sparse(6);
        double[] rhs = new double[6], known = [1, 2, -3, -4, 5, 6];
        for (int i = 0; i < 6; i++)
        {
            k.Add(i, i, 6); rhs[i] = 6 * known[i];
        }
        foreach (var (i, j) in new[] { (0, 4), (0, 3), (1, 3), (2, 4), (1, 5), (2, 5) })
        {
            k.Add(i, j, -1); rhs[i] -= known[j]; rhs[j] -= known[i];
        }
        var x = k.Factorize().Solve(rhs);
        for (int i = 0; i < x.Length; i++) Assert.Equal(known[i], x[i], 12);
        Assert.Throws<OperationCanceledException>(() => k.Factorize(new(true)));
    }
    [Fact]
    public void DktRigidTiltAndConstantCurvature()
    {
        var m = new Elastic(30e9, .2, 0);
        var p = new WallTriangle("p", 0, 1, 2, m, .1, Bending: 1);
        var k = ThinShell.Matrix(new(2, 0, 0), new(0, 1, 0), p);
        double Energy(double[] u)
        {
            double total = 0;
            for (int i = 0; i < 18; i++) for (int j = 0; j < 18; j++) total += u[i] * k[i, j] * u[j];
            return total;
        }
        var v = new double[18];
        v[8] = 2; v[4] = v[10] = v[16] = -1;
        Assert.InRange(Math.Abs(Energy(v)), 0, 1e-6);
        v[4] = v[16] = 0; v[10] = -2;
        Assert.InRange(Math.Abs(Energy(v) / (30e9 * .001 / (12 * .96)) - 1), 0, 1e-10);
    }
    [Fact]
    public void ReleasedFrameHasNoEndMoment()
    {
        var k = Elements.Beam(new(3, 0, 0), new(30e9, .2, 0), .2, .4, new(ReleaseI: true));
        for (int i = 0; i < 12; i++) { Assert.Equal(0, k[4, i]); Assert.Equal(0, k[5, i]); }
    }
    [Fact]
    public void MismatchedPreparationFails()
    {
        var temp = Path.GetTempFileName();
        try
        {
            File.WriteAllText(temp, "{\"sourceHash\":\"different\"}");
            Assert.Throws<InvalidDataException>(() => ReferenceMesh.ConvertModel(Path.Combine(AppContext.BaseDirectory, "ThreeStory.e2k"), temp));
        }
        finally { File.Delete(temp); }
    }
}

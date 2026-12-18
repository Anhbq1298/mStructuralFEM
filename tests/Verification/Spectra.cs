using Structural.Analysis.AnalysisCases;
using Structural.Analysis.Results;
using Xunit;
public class Spectra
{
    static BuildingResult Pair()
    {
        double d = 1 / Math.Sqrt(2);
        return new(0, [1], [0, 0, 0, 0, 0, 0], [], [], 0, [
        new(2*Math.PI,[50,50,0],0,[d,d,0,0,0,0]),
 new(2*Math.PI,[50,50,0],0,[d,-d,0,0,0,0])], []);
    }
    static Spectrum Input => new([0, 4 * Math.PI], [0, 4], .05, 1, "CQC");
    [Fact]
    public void CoincidentModes()
    {
        var r = ResponseSpectrum.Analyze(Pair(), Input);
        Assert.Equal(2, r[0].ShearN, 10); Assert.Equal(2, r[1].SignedAtPositiveShear[1], 10);
        Assert.Equal(0, r[0].AbsoluteDisplacements[1], 10);
        Assert.Equal(2, r[0].AbsoluteDisplacements[0], 10);
    }
    [Fact]
    public void IndependentPeaks()
    {
        var r = ResponseSpectrum.Analyze(Pair(), Input with { Combination = "SRSS" });
        Assert.Equal(Math.Sqrt(2), r[0].ShearN, 10);
        var scaled = ResponseSpectrum.Analyze(Pair(), Input with { MinimumBaseShearN = 10 });
        Assert.Equal(10, scaled[0].ShearN, 10); Assert.Equal(10, scaled[0].SignedAtPositiveShear[0], 10);
    }
    [Fact]
    public void RejectMissingOrUnsortedOrdinates()
    {
        Assert.Throws<InvalidDataException>(() => ResponseSpectrum.Analyze(Pair(), Input with { Periods = [0, 1] }));
        Assert.Throws<InvalidDataException>(() => ResponseSpectrum.Analyze(Pair(), Input with { Periods = [1, 0] }));
    }
}

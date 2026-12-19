using Structural.Analysis.AnalysisCases;
using Structural.Analysis.Elements;
using Structural.Core.Domain;
using Xunit;

namespace Verification;

public sealed class ElementCatalogChecks
{
    private const double Mass = 250;
    private const double G = 9.80665;
    private static Building Model => new([new("P", "S", default, 0b111000)], [], [])
    {
        Others = [new GroundSpring("spring", 0, new(4e6, 1e6, 8e6), Mass * G)]
    };

    [Fact]
    public void NewElementKindIsSolvedWithoutChangingTheSolver()
    {
        var catalog = ElementCatalog.Default.With<GroundSpring>((record, _) => new GroundSpring.Element(record));
        var request = new AnalysisRequest(Modes: 2, Loads: [new(0, Fx: 2000)]);
        var result = new BuildingAnalysis(catalog).Solve(Model, request);
        Assert.Equal(2000 / 4e6, result.U[0], 12);
        Assert.Equal(-Mass * G / 8e6, result.U[2], 12);
        Assert.Equal(2 * Math.PI * Math.Sqrt(Mass / 1e6), result.Modes[0].Period, 9);
        Assert.Equal(2 * Math.PI * Math.Sqrt(Mass / 4e6), result.Modes[1].Period, 9);
    }

    [Fact]
    public void UnknownElementKindIsRejected()
    {
        var error = Assert.Throws<InvalidDataException>(() => new BuildingAnalysis().Solve(Model, new AnalysisRequest()));
        Assert.StartsWith("MS1605", error.Message);
    }
}

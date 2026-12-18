namespace Structural;

public record Study(Building Model, BuildingResult Result, bool StoryPDelta);
public sealed class BuildingStudy(IBuildingSolver solver)
{
    public Study Read(string path, bool storyPDelta, int count = 6, CancellationToken token = default, bool stability = false)
    {
        var model = path.EndsWith(".mstructural", StringComparison.OrdinalIgnoreCase) ? NativeBuilding.Read(path, token) : BuildingText.Parse(File.ReadLines(path));
        return new(model, solver.Solve(model, count, token, storyPDelta, stability), storyPDelta);
    }
}
public record StressCheck(string Frame, string End, double PeakNormalPa, double Ratio);
public static class ElasticScreen
{
    // User-supplied symmetric elastic stress limit, no code resistance model.
    public static StressCheck[] Check(Study study, double limitPa)
    {
        if (!(limitPa > 0 && double.IsFinite(limitPa))) throw new ArgumentOutOfRangeException(nameof(limitPa));
        if (study.Model.Frames.Any(frame => frame.UsesGeneralSection))
        {
            throw new InvalidDataException("MS1203 The rectangular corner stress check cannot evaluate General sections.");
        }
        return study.Model.Frames.SelectMany((frame, index) =>
        {
            var a = study.Result.Actions[index]; double b = frame.Width, h = frame.Depth;
            return new[] { 0, 6 }.Select(i =>
            {
                double peak = (Math.Abs(a.Local[i]) + 6 * Math.Abs(a.Local[i + 4]) / b + 6 * Math.Abs(a.Local[i + 5]) / h) / (b * h);
                return new StressCheck(frame.Id, i == 0 ? "I" : "J", peak, peak / limitPa);
            });
        }).ToArray();
    }
}

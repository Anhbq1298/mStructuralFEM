using Structural.Analysis.Results;
using Structural.Core.Domain;
namespace Structural.Design.DesignCodes;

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

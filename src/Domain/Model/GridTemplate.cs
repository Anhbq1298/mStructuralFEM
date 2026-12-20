using System.Collections.Immutable;

namespace Structural.Core.Domain;

/// <summary>Adds an orthogonal grid to the blank model. Lettered lines cross X and numbered lines cross Y.</summary>
public static class GridTemplate
{
    public static PhysicalModel Create(ImmutableArray<double> bayX, ImmutableArray<double> bayY, int levels, double heightM, string name = "G1")
    {
        if (bayX.IsDefaultOrEmpty || bayY.IsDefaultOrEmpty || bayX.Length > 200 || bayY.Length > 200 ||
            bayX.Concat(bayY).Any(b => !double.IsFinite(b) || b <= 0))
        {
            throw new ArgumentException("Use 1 to 200 positive bay widths in metres each way.", nameof(bayX));
        }
        static string Letters(int n) => n < 26 ? ((char)('A' + n)).ToString() : Letters(n / 26 - 1) + (char)('A' + n % 26);
        static IEnumerable<double> Ordinates(ImmutableArray<double> bays) => Enumerable.Range(0, bays.Length + 1).Select(i => bays.Take(i).Sum());
        var lines = Ordinates(bayX).Select((v, i) => new GridLine(Letters(i), GridAxis.X, v))
            .Concat(Ordinates(bayY).Select((v, i) => new GridLine((i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture), GridAxis.Y, v)));
        var model = BlankModel.Create(levels, heightM);
        return model with { Definitions = model.Definitions with { Grids = [new(name, 0, 0, 0, [.. lines])] } };
    }
}

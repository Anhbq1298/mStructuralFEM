using Structural.Application.Results;

namespace Structural.Hosts.Desktop;

/// <summary>Shows result columns in the display units. Angles of result tables stay in radians.</summary>
internal static class ResultUnits
{
    public static string Header(ResultColumn column, UnitDisplayService units)
    {
        string unit = column.Quantity switch
        {
            ResultQuantity.Percent => "%",
            ResultQuantity.Seconds => "s",
            ResultQuantity.Hertz => "Hz",
            ResultQuantity.Angle => "rad",
            // Force times length over length is written out, because it is not a plain force.
            ResultQuantity.MomentPerLength => $"{units.Symbol(Dimension.Moment)}/{units.Symbol(Dimension.Distance)}",
            _ => units.Symbol(DimensionOf(column.Quantity))
        };
        return unit == "" ? column.Name : $"{column.Name} ({unit})";
    }

    public static double Value(double si, ResultColumn column, UnitDisplayService units) => units.Convert(si, DimensionOf(column.Quantity));

    private static Dimension DimensionOf(ResultQuantity quantity) => quantity switch
    {
        ResultQuantity.Length => Dimension.Distance,
        ResultQuantity.Force or ResultQuantity.MomentPerLength => Dimension.Load,
        ResultQuantity.Moment => Dimension.Moment,
        ResultQuantity.ForcePerLength => Dimension.LineLoad,
        _ => Dimension.None
    };
}

namespace Structural.Hosts.Desktop;

/// <summary>A force unit and a length unit, as powers of ten of the newton and the metre.</summary>
internal sealed record UnitSet(string ForceName, int ForceExponent, string LengthName, int LengthExponent)
{
    public string Title => $"{ForceName}, {LengthName}";
}

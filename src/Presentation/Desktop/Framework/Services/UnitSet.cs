namespace Structural.Hosts.Desktop;

/// <summary>A force unit in newtons and a length unit in metres.</summary>
internal sealed record UnitSet(string ForceName, double Force, string LengthName, double Length)
{
    public string Title => $"{ForceName}, {LengthName}";
    public override string ToString() => Title;
}

namespace Structural.Hosts.Desktop;

/// <summary>A distance from end I and the load there. A blank row is ignored.</summary>
internal sealed record LoadRow(NumericField Distance, NumericField Value)
{
    public bool IsUsed => Distance.Value != null && Value.Value != null;
    public bool IsHalf => Distance.Value == null != (Value.Value == null);
}

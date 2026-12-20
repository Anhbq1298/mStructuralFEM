namespace Structural.Core.Domain;

/// <summary>
/// Load on one frame element in global axes. From and To are distances from its first node in m.
/// N/m or N m/m that varies linearly between them, or N or N m at one point when they are equal.
/// It acts on the line between the nodes, so an insertion point makes it eccentric to the section.
/// </summary>
public readonly record struct FrameLoad(int Frame, double From, double To, V3 Start, V3 End, bool Moment = false)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsPoint => From == To;

    public FrameLoad Scale(double factor) => this with { Start = Start * factor, End = End * factor };
}

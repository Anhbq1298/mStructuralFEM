namespace Structural.Core.Domain;

/// <summary>Prescribed movement of one restrained analytical node in global axes. m and rad.</summary>
public readonly record struct JointMovement(int Node, V3 Translation, V3 Rotation = default)
{
    public double this[int component] => component < 3 ? Translation[component] : Rotation[component - 3];
}

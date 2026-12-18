namespace Structural.Core.Diagnostics;

public readonly record struct DocVersion(Guid Value)
{
    public static DocVersion New() => new(Guid.NewGuid());
}

namespace Structural.Application.Commands;

internal static class InsertionPoint
{
    /// <summary>The same physical corner when local axis 3 flips.</summary>
    public static int Mirror(int point) => point switch
    {
        1 => 3,
        3 => 1,
        4 => 6,
        6 => 4,
        7 => 9,
        9 => 7,
        _ => point
    };
}

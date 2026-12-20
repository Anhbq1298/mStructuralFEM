namespace Structural.Hosts.Desktop;

internal static class EnumOptions
{
    public static IReadOnlyList<Option> Of<T>() where T : struct, Enum => [.. Enum.GetValues<T>().Select(v => new Option(v.ToString(), v))];
}

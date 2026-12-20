namespace Structural.Hosts.Desktop;

/// <summary>A named item with an optional number. A blank number leaves the item out.</summary>
internal sealed record AmountRow(string Key, string Name, bool Nested, NumericField Amount);

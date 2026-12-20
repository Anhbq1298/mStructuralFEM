namespace Structural.Application.Interop;

/// <summary>An unsaved model left behind by a program that did not close normally.</summary>
public sealed record RecoveryEntry(string Key, string Name, string? Source, DateTime SavedUtc);

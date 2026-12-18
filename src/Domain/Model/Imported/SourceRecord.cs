using System.Collections.Immutable;
namespace Structural.Core.Domain;

public record SourceRecord(int Line, string Type, ImmutableArray<string> Fields);

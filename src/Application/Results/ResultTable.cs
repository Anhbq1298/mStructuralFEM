using System.Collections.Immutable;

namespace Structural.Application.Results;

/// <summary>Rows of text and numbers. A cell is a string in a Text column and a double in any other.</summary>
public sealed record ResultTable(ResultTableKind Kind, ImmutableArray<ResultColumn> Columns, ImmutableArray<ImmutableArray<object>> Rows);

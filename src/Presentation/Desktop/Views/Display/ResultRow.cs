using Structural.Application.Results;
using System.Collections.Immutable;
using System.Globalization;

namespace Structural.Hosts.Desktop;

/// <summary>One table row. A cell becomes text only when the grid shows it.</summary>
internal sealed class ResultRow(ImmutableArray<object> cells, ImmutableArray<ResultColumn> columns, UnitDisplayService units)
{
    public string this[int index] => cells[index] is double value
        ? ResultUnits.Value(value, columns[index], units).ToString("G6", CultureInfo.CurrentCulture) : (string)cells[index];

    public bool Contains(string text) => cells.Any(c => c is string s && s.Contains(text, StringComparison.CurrentCultureIgnoreCase));
}

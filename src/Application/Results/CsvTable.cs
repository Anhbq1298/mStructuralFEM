using System.Globalization;
using System.Text;

namespace Structural.Application.Results;

/// <summary>Writes a table as comma-separated text. Text that a spreadsheet would run as a formula is written as plain text.</summary>
public static class CsvTable
{
    /// <param name="header">Column title with its unit.</param>
    /// <param name="value">Converts a stored number to the written unit.</param>
    public static string Write(ResultTable table, Func<ResultColumn, string> header, Func<double, ResultColumn, double> value, CancellationToken token = default)
    {
        var text = new StringBuilder();
        text.AppendJoin(',', table.Columns.Select(c => Cell(header(c)))).Append("\r\n");
        foreach (var row in table.Rows)
        {
            token.ThrowIfCancellationRequested();
            text.AppendJoin(',', row.Select((cell, i) => cell is double number
                ? value(number, table.Columns[i]).ToString("R", CultureInfo.InvariantCulture) : Cell((string)cell))).Append("\r\n");
        }
        return text.ToString();
    }

    private static string Cell(string text)
    {
        if (text.Length > 0 && "=+-@\t\r".Contains(text[0])) text = "'" + text;
        return text.AsSpan().ContainsAny(",\"\r\n") ? $"\"{text.Replace("\"", "\"\"")}\"" : text;
    }
}

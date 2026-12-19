using System.Globalization;
using System.Text;

namespace Structural.Application.Interop.E2k;

/// <summary>Formats records. Names are quoted, keywords and numbers are not.</summary>
internal sealed class E2kRows
{
    private readonly StringBuilder text = new();

    public static string Name(string value) => value.Any(c => c == '"' || char.IsControl(c))
        ? throw new InvalidDataException($"MS1801 ETABS text cannot hold the name {value}. Rename it first.")
        : $"\"{value}\"";

    public static string Number(double value) => (value == 0 ? 0 : value).ToString("R", CultureInfo.InvariantCulture);

    public void Section(string title) => text.Append($"\r\n$ {title}\r\n");

    public void Add(params IEnumerable<string> fields) => text.Append("  ").AppendJoin("  ", fields).Append("\r\n");

    public override string ToString() => text.ToString();
}

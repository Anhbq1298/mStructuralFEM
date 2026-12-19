using System.Collections.Immutable;
using System.Text;

namespace Structural.Application.Interop.E2k;

/// <summary>Counts what transferred and lists everything that changed or was left out.</summary>
public sealed record ExchangeReport(ImmutableSortedDictionary<string, int> Counts, ImmutableArray<ExchangeItem> Items)
{
    public override string ToString()
    {
        var text = new StringBuilder("Transferred\n");
        foreach (var (kind, count) in Counts) text.Append($"  {kind}: {count}\n");
        foreach (var (outcome, title) in new[] { (ExchangeOutcome.Mapped, "Mapped"), (ExchangeOutcome.NotTransferred, "Not transferred") })
        {
            var rows = Items.Where(i => i.Outcome == outcome).ToArray();
            text.Append($"{title}: {rows.Length}\n");
            foreach (var row in rows) text.Append($"  {row.Kind} {row.Item}: {row.Note}\n");
        }
        return text.ToString();
    }
}

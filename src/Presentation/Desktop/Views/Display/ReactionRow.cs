using Structural.Analysis.Results;
using Structural.Application.Results;

namespace Structural.Hosts.Desktop;

/// <summary>One reaction row of the results window, in kN and kN m. The result tables choose the joints.</summary>
internal sealed record ReactionRow(string Joint, string FX, string FY, string FZ, string MX, string MY, string MZ)
{
    public static IReadOnlyList<ReactionRow> Of(Study study)
    {
        var tables = ResultTables.Of(study);
        return [.. tables.Create(ResultTableKind.JointReactions, tables.Run.Sources[0]).Rows.Select(cells =>
        {
            string Value(int i) => ((double)cells[i] / 1000).ToString("F6");
            return new ReactionRow(cells[1] + " / " + cells[0], Value(2), Value(3), Value(4), Value(5), Value(6), Value(7));
        })];
    }
}

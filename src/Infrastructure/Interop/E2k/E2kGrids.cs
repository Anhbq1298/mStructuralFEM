using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Application.Interop.E2k;

/// <summary>Reads and writes Cartesian grid systems.</summary>
internal static class E2kGrids
{
    public static ImmutableArray<GridSystem> Read(ILookup<string, SourceRecord> tables, E2kUnits units, ImmutableArray<ExchangeItem>.Builder items)
    {
        static InvalidDataException Error(SourceRecord row, string message) => new($"MS1802 Line {row.Line} {row.Type}. {message}");
        static double Need(SourceRecord row, string key) =>
            EtabsCatalog.Number(row, EtabsCatalog.Field(row, key, 1) ?? throw Error(row, $"Missing {key}."));
        var lines = tables["GRID"].ToLookup(r => r.Fields[0], StringComparer.Ordinal);
        var systems = ImmutableArray.CreateBuilder<GridSystem>();
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var row in tables["GRIDSYSTEM"])
        {
            string name = row.Fields[0];
            if (!names.Add(name)) throw Error(row, "Repeated grid system.");
            if (EtabsCatalog.Field(row, "TYPE", 1) != "CARTESIAN")
            {
                items.Add(new(name, "Grid system", ExchangeOutcome.NotTransferred, "Only Cartesian grids are supported."));
                continue;
            }
            systems.Add(new(name, Need(row, "UX") * units.MetresPerLength, Need(row, "UY") * units.MetresPerLength, Need(row, "RZ"),
                [.. lines[name].Select(line => new GridLine(
                    EtabsCatalog.Field(line, "LABEL", 1) ?? throw Error(line, "Missing LABEL."),
                    EtabsCatalog.Field(line, "DIR", 1) switch
                    {
                        "X" => GridAxis.X,
                        "Y" => GridAxis.Y,
                        _ => throw Error(line, "Expected DIR X or Y.")
                    },
                    Need(line, "COORD") * units.MetresPerLength, EtabsCatalog.Field(line, "VISIBLE", 1) != "No",
                    EtabsCatalog.Field(line, "BUBBLELOC", 1) != "Start"))]));
        }
        if (lines.FirstOrDefault(g => !names.Contains(g.Key)) is { } orphan) throw Error(orphan.First(), "Unknown grid system.");
        return systems.Count == 0 ? default : systems.ToImmutable();
    }

    public static void Write(ImmutableArray<GridSystem> grids, E2kUnits units, E2kRows rows)
    {
        string Length(double metres) => E2kRows.Number(metres / units.MetresPerLength);
        rows.Section("GRIDS");
        foreach (var grid in grids)
        {
            rows.Add("GRIDSYSTEM", E2kRows.Name(grid.Name), "TYPE", E2kRows.Name("CARTESIAN"), "UX", Length(grid.X), "UY", Length(grid.Y),
                "RZ", E2kRows.Number(grid.RotationDegrees));
        }
        foreach (var grid in grids)
        {
            foreach (var line in grid.Lines)
            {
                rows.Add("GRID", E2kRows.Name(grid.Name), "LABEL", E2kRows.Name(line.Label), "DIR", E2kRows.Name(line.Axis.ToString()),
                    "COORD", Length(line.Ordinate), "VISIBLE", E2kRows.Name(line.Visible ? "Yes" : "No"),
                    "BUBBLELOC", E2kRows.Name(line.BubbleAtEnd ? "End" : "Start"));
            }
        }
    }
}

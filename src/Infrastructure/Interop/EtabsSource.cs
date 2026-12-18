using Structural.Core.Domain;
using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Structural.Application.Interop;

public static partial class NativeBuilding
{
    private static readonly HashSet<string> Excluded = new(StringComparer.Ordinal)
    {
        "TITLE1", "TITLE2", "PROJECTINFO", "DBTABLESET", "DBTABLESETTABLEKEY",
        "DBTABLESETLOADPATTERN", "DBTABLESETCOMBO", "END"
    };

    [GeneratedRegex("\\G\\s*(?:\"(?<quoted>[^\"]*)\"|(?<word>[^\\s\"]+))")]
    private static partial Regex SourceToken();

    public static ImmutableArray<SourceRecord> ReadSourceRecords(IEnumerable<string> lines,
        CancellationToken token = default)
    {
        var records = ImmutableArray.CreateBuilder<SourceRecord>();
        bool comment = false;
        int line = 0;
        foreach (var raw in lines)
        {
            token.ThrowIfCancellationRequested();
            line++;
            var text = raw.Trim();
            if (text.Length == 0 || text.StartsWith('$')) continue;
            if (text == "STARTCOMMENTS")
            {
                comment = true;
                continue;
            }
            if (text == "ENDCOMMENTS")
            {
                comment = false;
                continue;
            }
            if (comment) continue;
            var fields = ImmutableArray.CreateBuilder<string>();
            int offset = 0;
            foreach (Match match in SourceToken().Matches(text))
            {
                fields.Add(match.Groups["quoted"].Success ? match.Groups["quoted"].Value : match.Groups["word"].Value);
                offset += match.Length;
            }
            if (offset != text.Length || fields.Count == 0)
            {
                throw new InvalidDataException($"MS1700 Line {line} has an invalid quoted field.");
            }
            string kind = fields[0];
            if (Excluded.Contains(kind)) continue;
            fields.RemoveAt(0);
            records.Add(new(line, kind, fields.ToImmutable()));
        }
        if (comment) throw new InvalidDataException($"MS1700 Unclosed comments at line {line}.");
        return records.ToImmutable();
    }

    // A separate destination preserves both the original model and the original source.
    public static void AttachSource(string source, string physical, string destination, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        if (File.Exists(destination)) throw new InvalidDataException("MS1700 Choose a new destination.");
        var model = ReadPhysical(physical, token);
        var preparation = model.Imported;
        if (preparation?.Input is not { } input)
        {
            throw new InvalidDataException("MS1700 Expected a prepared version 2 model with a source hash.");
        }
        var bytes = File.ReadAllBytes(source);
        string hash = Convert.ToHexString(SHA256.HashData(bytes));
        if (!hash.Equals(input.SourceHash, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException("MS1700 Source hash does not match the model.");
        }
        var text = new UTF8Encoding(false, true).GetString(bytes).TrimStart('\uFEFF');
        var records = ReadSourceRecords(text.Split('\n'), token);
        var updated = model with { Imported = preparation with { Input = input with { SourceRecords = records } } };
        updated = updated with { Imported = updated.Imported with { Binding = SnapshotEncoding.Binding(updated) } };
        _ = EtabsCatalog.Build(updated, token);
        WritePhysical(destination, updated, token, replace: false);
    }
}

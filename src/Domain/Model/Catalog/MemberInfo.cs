using Structural.Core.Diagnostics;
using System.Collections.Immutable;
namespace Structural.Core.Domain;

public record MemberInfo(MemberFamily Family, MemberRole Role, string Label, string Story, string Section,
 string SourceType, string Orientation, string Validation, ImmutableArray<int> ElementIndices)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public MemberId Id => new(Family, Label, Story);

    [System.Text.Json.Serialization.JsonIgnore]
    public Diagnostic Diagnostic
    {
        get
        {
            var (code, severity) = Validation switch
            {
                "Override" => ("MS1104", Severity.Info),
                "Verified" => ("MS1100", Severity.Info),
                "Inferred" => ("MS1101", Severity.Info),
                "Section conflict" => ("MS1102", Severity.Warning),
                "Check geometry" => ("MS1103", Severity.Warning),
                _ => throw new InvalidDataException("Unknown member validation status.")
            };
            return new(code, severity, Id.Location, $"{Validation} ({Orientation}, {Section})");
        }
    }

    public int Elements => ElementIndices.Length;
}

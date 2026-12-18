using Structural.Core.Diagnostics;
using System.Collections.Immutable;
namespace Structural.Core.Domain;

public enum MemberFamily { Frame, Shell }
public enum MemberRole { Beam, Column, Brace, Floor, Wall, Review, Null }
public readonly record struct MemberId(MemberFamily Family, string Label, string Story)
{
    public ObjectRef Location => new(Family.ToString(), Label, Story);
}

public sealed record CatalogReport(ImmutableArray<MemberInfo> Members, ValidationResult Validation);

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
public static class MemberCatalog
{
    // Angular tolerance is a classification convention, not a modeling constraint.
    static string Direction(V3 v, bool normal)
    {
        double length = v.Length();
        if (!double.IsFinite(length) || length < 1e-12) return "Degenerate";
        var tolerance = normal ? Conventions.PanelOrientationTolerance : Conventions.HorizontalSineTolerance;
        if (Math.Abs(v.Z) <= tolerance * length)
        {
            return normal ? "Vertical" : "Horizontal";
        }
        if (normal && double.Hypot(v.X, v.Y) <= Conventions.PanelOrientationTolerance * length)
        {
            return "Horizontal";
        }
        if (!normal && Conventions.IsVertical(v * (1 / length)))
        {
            return "Vertical";
        }
        return "Inclined";
    }
    public static ImmutableArray<MemberInfo> Classify(Building b) => Classify(b, default);

    public static ImmutableArray<MemberInfo> Classify(Building b, CancellationToken token)
    {
        var report = Inspect(b, token);
        report.Validation.ThrowIfInvalid();
        return report.Members;
    }

    public static CatalogReport Inspect(Building b, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        var diagnostics = new DiagnosticBag();
        var result = ImmutableArray.CreateBuilder<MemberInfo>();
        if (b.Nodes.IsDefault || b.Frames.IsDefault || b.Panels.IsDefault)
        {
            diagnostics.Error("MS1001", new("Document", "Model"), "Missing geometry collections.");
            return new([], diagnostics.Result());
        }
        var frames = new bool[b.Frames.Length];
        var shells = new bool[b.Panels.Length];
        var sections = new Dictionary<string, string>();
        if (b.Input is { } input && !input.SourceRecords.IsDefault)
        {
            foreach (var record in input.SourceRecords)
            {
                token.ThrowIfCancellationRequested();
                if (record?.Type != "SHELLPROP" || record.Fields.IsDefaultOrEmpty || record.Fields[0] == null)
                {
                    continue;
                }
                int property = record.Fields.IndexOf("PROPTYPE");
                if (property > 0 && property + 1 < record.Fields.Length)
                {
                    sections[record.Fields[0]] = record.Fields[property + 1];
                }
            }
        }
        bool ValidPoint(int i) => i >= 0 && i < b.Nodes.Length && b.Nodes[i] != null;
        V3 Point(int i) => b.Nodes[i].Position;
        string ShellDirection(int i, int j, int k) => Direction((Point(j) - Point(i)).Cross(Point(k) - Point(i)), true);
        void Add(PhysicalObject o)
        {
            token.ThrowIfCancellationRequested();
            var location = new ObjectRef("Object", o?.Label ?? "?", o?.Story ?? "");
            if (o == null || o.Joints.IsDefaultOrEmpty || o.Joints.Length < 2 ||
                o.Joints.Any(i => !ValidPoint(i)) || o.ElementIndices.IsDefaultOrEmpty ||
                o.Type == null || o.Section == null || string.IsNullOrWhiteSpace(o.Label))
            {
                diagnostics.Error("MS1005", location, "Incomplete physical member links or metadata.");
                return;
            }
            bool frame = o.Joints.Length == 2;
            var used = frame ? frames : shells;
            var orientations = new HashSet<string>();
            if (frame) orientations.Add(Direction(Point(o.Joints[1]) - Point(o.Joints[0]), false));
            else
            {
                V3 normal = default;
                for (int i = 1; i + 1 < o.Joints.Length; i++)
                {
                    var n = (Point(o.Joints[i]) - Point(o.Joints[0])).Cross(Point(o.Joints[i + 1]) - Point(o.Joints[0]));
                    if (n.Length() > normal.Length()) normal = n;
                }
                orientations.Add(Direction(normal, true));
            }
            bool mismatch = false;
            bool broken = false;
            foreach (int index in o.ElementIndices)
            {
                token.ThrowIfCancellationRequested();
                if (index < 0 || index >= used.Length || used[index])
                {
                    diagnostics.Error("MS1005", location, $"Invalid or duplicate mesh link {index}.");
                    broken = true;
                    continue;
                }
                used[index] = true;
                if (frame)
                {
                    var f = b.Frames[index];
                    if (f == null || !ValidPoint(f.I) || !ValidPoint(f.J))
                    {
                        diagnostics.Error("MS1005", location, $"Invalid frame connectivity at link {index}.");
                        broken = true;
                        continue;
                    }
                    orientations.Add(Direction(Point(f.J) - Point(f.I), false));
                    mismatch |= o.Section != f.Section;
                }
                else
                {
                    var t = b.Panels[index];
                    if (t == null || !ValidPoint(t.I) || !ValidPoint(t.J) || !ValidPoint(t.K))
                    {
                        diagnostics.Error("MS1005", location, $"Invalid shell connectivity at link {index}.");
                        broken = true;
                        continue;
                    }
                    orientations.Add(ShellDirection(t.I, t.J, t.K));
                    mismatch |= o.Section != t.Section;
                }
            }
            if (broken)
            {
                return;
            }
            string orientation = orientations.Count == 1 ? orientations.Single() : "Mixed";
            var geometric = (frame, orientation) switch
            {
                (true, "Vertical") => MemberRole.Column,
                (true, "Horizontal") => MemberRole.Beam,
                (true, "Inclined") => MemberRole.Brace,
                (false, "Horizontal") => MemberRole.Floor,
                (false, "Vertical") => MemberRole.Wall,
                _ => MemberRole.Review
            };
            var declared = o.Type.ToUpperInvariant() switch
            {
                "COLUMN" => MemberRole.Column,
                "BEAM" => MemberRole.Beam,
                "BRACE" => MemberRole.Brace,
                "FLOOR" or "SLAB" => MemberRole.Floor,
                "WALL" => MemberRole.Wall,
                _ => MemberRole.Review
            };
            var sectionRole = frame ? MemberRole.Review : sections.GetValueOrDefault(o.Section) switch
            {
                "Wall" => MemberRole.Wall,
                "Slab" or "Deck" => MemberRole.Floor,
                _ => MemberRole.Review
            };
            var role = declared != MemberRole.Review ? declared : sectionRole != MemberRole.Review ? sectionRole : geometric;
            string status;
            if (mismatch || sectionRole != MemberRole.Review && role != sectionRole) status = "Section conflict";
            else if (geometric == MemberRole.Review || role != geometric) status = "Check geometry";
            else if (declared == MemberRole.Review && sectionRole == MemberRole.Review) status = "Inferred";
            else status = "Verified";
            if (status is "Section conflict" or "Check geometry") role = MemberRole.Review;
            if (frame && o.RoleOverride is { } requested && status != "Section conflict")
            {
                role = requested switch
                {
                    FrameRole.Beam => MemberRole.Beam,
                    FrameRole.Column => MemberRole.Column,
                    FrameRole.Brace => MemberRole.Brace,
                    FrameRole.Null => MemberRole.Null,
                    _ => throw new InvalidDataException("MS1202 Invalid role override.")
                };
                status = "Override";
            }
            var member = new MemberInfo(frame ? MemberFamily.Frame : MemberFamily.Shell, role, o.Label, o.Story, o.Section, o.Type, orientation, status, o.ElementIndices);
            diagnostics.Add(member.Diagnostic);
            result.Add(member);
        }
        var objects = b.Input?.Objects ?? b.Members;
        if (!objects.IsDefaultOrEmpty)
        {
            foreach (var obj in objects)
            {
                Add(obj);
            }
        }
        for (int i = 0; i < frames.Length; i++)
        {
            token.ThrowIfCancellationRequested();
            if (frames[i])
            {
                continue;
            }
            var frame = b.Frames[i];
            if (objects.IsDefaultOrEmpty && frame != null && ValidPoint(frame.J))
            {
                Add(new(frame.Id, b.Nodes[frame.J].Story, "", frame.Section, [frame.I, frame.J], [i], 0));
            }
            else
            {
                diagnostics.Error("MS1005", new("Frame", frame?.Id ?? "?"), "Missing physical owner or invalid connectivity.");
            }
        }
        for (int i = 0; i < shells.Length; i++)
        {
            token.ThrowIfCancellationRequested();
            if (shells[i])
            {
                continue;
            }
            var panel = b.Panels[i];
            if (objects.IsDefaultOrEmpty && panel != null && ValidPoint(panel.K))
            {
                Add(new(panel.Id, b.Nodes[panel.K].Story, "", panel.Section, [panel.I, panel.J, panel.K], [i], 0));
            }
            else
            {
                diagnostics.Error("MS1005", new("Shell", panel?.Id ?? "?"), "Missing physical owner or invalid connectivity.");
            }
        }
        return new(result.ToImmutable(), diagnostics.Result());
    }
}

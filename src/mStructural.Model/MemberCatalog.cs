using System.Collections.Immutable;
namespace Structural;

public enum MemberFamily { Frame, Shell }
public enum MemberRole { Beam, Column, Brace, Floor, Wall, Review }
public record MemberInfo(MemberFamily Family, MemberRole Role, string Label, string Story, string Section,
 string SourceType, string Orientation, string Validation, ImmutableArray<int> ElementIndices)
{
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
    public static ImmutableArray<MemberInfo> Classify(Building b)
    {
        var result = ImmutableArray.CreateBuilder<MemberInfo>();
        var frames = new bool[b.Frames.Length]; var shells = new bool[b.Panels.Length];
        var sections = new Dictionary<string, string>();
        if (b.Input is { } input)
            foreach (var r in input.SourceRecords.Where(r => r.Type == "SHELLPROP"))
            {
                int i = r.Fields.IndexOf("PROPTYPE");
                if (i > 0 && i + 1 < r.Fields.Length) sections[r.Fields[0]] = r.Fields[i + 1];
            }
        V3 Point(int i) => b.Nodes[i].Position;
        string ShellDirection(int i, int j, int k) => Direction((Point(j) - Point(i)).Cross(Point(k) - Point(i)), true);
        void Add(PhysicalObject o)
        {
            if (o.Joints.Length < 2 || o.Joints.Any(i => i < 0 || i >= b.Nodes.Length) || o.ElementIndices.IsDefaultOrEmpty) throw new InvalidDataException($"Incomplete links for {o.Label} at {o.Story}.");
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
            foreach (int index in o.ElementIndices)
            {
                if (index < 0 || index >= used.Length || used[index]) throw new InvalidDataException($"Invalid or duplicate mesh link for {o.Label} at {o.Story}.");
                used[index] = true;
                if (frame)
                {
                    var f = b.Frames[index];
                    orientations.Add(Direction(Point(f.J) - Point(f.I), false));
                    mismatch |= o.Section != f.Section;
                }
                else
                {
                    var t = b.Panels[index];
                    orientations.Add(ShellDirection(t.I, t.J, t.K));
                    mismatch |= o.Section != t.Section;
                }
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
            result.Add(new(frame ? MemberFamily.Frame : MemberFamily.Shell, role, o.Label, o.Story, o.Section, o.Type, orientation, status, o.ElementIndices));
        }
        var objects = b.Input?.Objects ?? b.Members;
        if (!objects.IsDefaultOrEmpty)
        {
            foreach (var o in objects) Add(o);
            if (frames.Contains(false) || shells.Contains(false)) throw new InvalidDataException("Missing physical member links.");
        }
        else
        {
            for (int i = 0; i < b.Frames.Length; i++)
            {
                var f = b.Frames[i]; Add(new(f.Id, b.Nodes[f.J].Story, "", f.Section, [f.I, f.J], [i], 0));
            }
            for (int i = 0; i < b.Panels.Length; i++)
            {
                var p = b.Panels[i]; Add(new(p.Id, b.Nodes[p.K].Story, "", p.Section, [p.I, p.J, p.K], [i], 0));
            }
        }
        return result.ToImmutable();
    }
}

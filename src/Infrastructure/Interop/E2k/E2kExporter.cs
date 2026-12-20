using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Application.Interop.E2k;

/// <summary>Writes the physical model as ETABS text. Geometry that cannot be expressed is rejected.
/// Assignments without a confirmed keyword are left out and reported.</summary>
public static class E2kExporter
{
    private const string Unconfirmed = "No keyword confirmed against a file saved by ETABS 22.";

    public static E2kExport Export(PhysicalModel model, E2kUnits? fileUnits = null, CancellationToken token = default)
    {
        model.Validate(token).ThrowIfInvalid();
        model = model.WithNames();
        var units = fileUnits ?? E2kUnits.NewtonMetre;
        var d = model.Definitions;
        var rows = new E2kRows();
        var items = ImmutableArray.CreateBuilder<ExchangeItem>();
        var counts = ImmutableSortedDictionary.CreateBuilder<string, int>(StringComparer.Ordinal);
        void Note(string item, string kind, ExchangeOutcome outcome, string note) => items.Add(new(item, kind, outcome, note));
        void Lost(string item, string kind, string note) => Note(item, kind, ExchangeOutcome.NotTransferred, note);
        static string Q(string value) => E2kRows.Name(value);
        static string N(double value) => E2kRows.Number(value);
        string Length(double metres) => N(metres / units.MetresPerLength);
        static string At(IStructuralObject o) => $"{o.Label} @ {o.Story.Value}";

        var stories = d.Stories.OrderBy(s => s.Elevation).ToArray();
        var level = stories.Select((s, i) => (s.Id, i)).ToDictionary(x => x.Id, x => x.i);
        var points = model.Points.ToDictionary(p => p.Id);
        var connected = model.Frames.SelectMany(f => new[] { f.I, f.J }).Concat(model.Areas.SelectMany(a => a.Corners)).ToHashSet();

        // One plan label per location. ETABS joins the same plan point across stories.
        var taken = model.Frames.Select(f => f.Label).Concat(model.Areas.Select(a => a.Label)).ToHashSet(StringComparer.Ordinal);
        var plan = new Dictionary<(double X, double Y), string>();
        var joint = new Dictionary<ObjectId, string>();
        var used = new List<PointObject>();
        string Next(string prefix)
        {
            int i = 1;
            while (taken.Contains(prefix + i)) i++;
            taken.Add(prefix + i);
            return prefix + i;
        }
        var seen = new HashSet<(double, double, StoryId)>();
        foreach (var p in model.Points.OrderBy(p => level[p.Story]).ThenBy(p => p.Label, StringComparer.Ordinal))
        {
            token.ThrowIfCancellationRequested();
            if (!connected.Contains(p.Id) && model.Imported != null)
            {
                Lost(At(p), "Point", "Analysis-only joint of the imported mesh.");
                continue;
            }
            if (Math.Abs(p.Position.Z - stories[level[p.Story]].Elevation) > 1e-9)
            {
                throw new InvalidDataException($"MS1801 Point {At(p)} is off its story level. This export needs joints on story levels.");
            }
            var xy = (p.Position.X + 0.0, p.Position.Y + 0.0);
            if (!seen.Add((xy.Item1, xy.Item2, p.Story)))
            {
                throw new InvalidDataException($"MS1801 Point {At(p)} coincides with another point. Merge them first.");
            }
            if (!plan.TryGetValue(xy, out string? label))
            {
                label = taken.Add(p.Label) ? p.Label : Next("");
                plan.Add(xy, label);
            }
            if (label != p.Label) Note(At(p), "Point", ExchangeOutcome.Mapped, $"Written as plan point {label}.");
            joint.Add(p.Id, label);
            used.Add(p);
        }

        // Object stiffness factors have no confirmed assignment keyword, so they move to a copy of the section.
        var frameCopies = new Dictionary<(string, FrameModifiers), string>();
        var shellCopies = new Dictionary<(string, ShellModifiers), string>();
        var frameNames = d.FrameSections.Select(s => s.Id.Value).ToHashSet(StringComparer.Ordinal);
        var shellNames = d.ShellSections.Select(s => s.Id.Value).ToHashSet(StringComparer.Ordinal);
        static string Copy(HashSet<string> names, string source)
        {
            int i = 1;
            while (!names.Add($"{source} m{i}")) i++;
            return $"{source} m{i}";
        }
        string FrameName(FrameObject f)
        {
            var a = f.Factors;
            var m = a == null ? new FrameModifiers() : new(a.Axial, a.ShearY, a.ShearZ, a.Torsion, a.Iy, a.Iz);
            if (m == new FrameModifiers()) return f.Section.Value;
            if (!frameCopies.TryGetValue((f.Section.Value, m), out string? name))
            {
                frameCopies.Add((f.Section.Value, m), name = Copy(frameNames, f.Section.Value));
            }
            Note(At(f), "Frame", ExchangeOutcome.Mapped, $"Stiffness modifiers moved to section {name}.");
            return name;
        }
        string ShellName(AreaObject a)
        {
            var m = a.Modifiers with { Mass = 1, Weight = 1 };
            if (m == ShellModifiers.One) return a.Section.Value;
            if (!shellCopies.TryGetValue((a.Section.Value, m), out string? name))
            {
                shellCopies.Add((a.Section.Value, m), name = Copy(shellNames, a.Section.Value));
            }
            Note(At(a), "Area", ExchangeOutcome.Mapped, $"Stiffness modifiers moved to section {name}.");
            return name;
        }

        var placed = new Dictionary<ObjectId, (string Label, string Story)>();
        var topology = new Dictionary<string, string>(StringComparer.Ordinal);
        var assigned = new HashSet<(string, StoryId)>();
        // A label names one plan shape. The same label with another shape gets a new one.
        string Shape(IStructuralObject o, string kind, string prefix, string shape, StoryId story)
        {
            string label = o.Label;
            if (topology.TryGetValue(label, out var existing) && existing != shape || !assigned.Add((label, story)))
            {
                label = topology.FirstOrDefault(t => t.Value == shape && !assigned.Contains((t.Key, story))).Key ?? Next(prefix);
                assigned.Add((label, story));
                Note(At(o), kind, ExchangeOutcome.Mapped, $"Written with label {label}. ETABS allows one plan shape per label.");
            }
            topology[label] = shape;
            return label;
        }
        var lineRows = new List<string[]>();
        var lineAssign = new List<string[]>();
        var areaRows = new List<string[]>();
        var areaAssign = new List<string[]>();
        foreach (var f in model.Frames.OrderBy(f => level[f.Story]).ThenBy(f => f.Label, StringComparer.Ordinal))
        {
            token.ThrowIfCancellationRequested();
            var (i, j) = (points[f.I], points[f.J]);
            int drop = level[j.Story] - level[i.Story];
            if (drop < 0)
            {
                throw new InvalidDataException($"MS1801 Frame {At(f)} runs downward. Reverse it so that end J is on the upper story.");
            }
            if (f.Story != j.Story) Note(At(f), "Frame", ExchangeOutcome.Mapped, $"Assigned to story {j.Story.Value}, where end J is.");
            var role = f.Role(points);
            if (role == FrameRole.Null)
            {
                role = (f with { RoleOverride = null }).Role(points);
                Note(At(f), "Frame", ExchangeOutcome.Mapped, $"Null design role written as {role}.");
            }
            string[] shape = [role.ToString().ToUpperInvariant(), Q(joint[f.I]), Q(joint[f.J]), N(drop)];
            int before = topology.Count;
            string label = Shape(f, "Frame", role == FrameRole.Column ? "C" : role == FrameRole.Beam ? "B" : "D", string.Join(' ', shape), j.Story);
            if (topology.Count != before) lineRows.Add(["LINE", Q(label), .. shape]);
            var row = new List<string> { "LINEASSIGN", Q(label), Q(j.Story.Value), "SECTION", Q(FrameName(f)) };
            bool truss = d.FrameSections.Single(s => s.Id == f.Section).Behavior == FrameBehavior.Truss;
            var settings = truss ? (f.Assignments ?? new()) with { Releases = EndReleases.Truss }
                : f.Assignments ?? new(f.Factors?.ReleaseI == true ? EndReleases.PinnedI : default);
            row.AddRange(["CARDINALPT", N(settings.CardinalPoint)]);
            if (f.Factors is { Angle: not 0 } turned) row.AddRange(["ANG", N(Math.Round(turned.Angle * 180 / Math.PI, 10))]);
            var released = new List<string>();
            foreach (var (end, values) in new[] { ("I", settings.Releases.I.Components()), ("J", settings.Releases.J.Components()) })
            {
                for (int c = 0; c < values.Length; c++)
                {
                    if (values[c] == 0) released.Add(E2kSchema.Releases[c] + end);
                    else if (values[c] != null) Lost(At(f), "Frame", $"Partial fixity {E2kSchema.Releases[c]} at end {end}. {Unconfirmed}");
                }
            }
            if (released.Count > 0) row.AddRange(["RELEASE", Q(string.Join(' ', released))]);
            if (settings.Stations is { } stations) row.AddRange(["MINNUMSTA", N(stations.Count)]);
            if (settings.Offsets != default) Lost(At(f), "Frame", $"End length offsets. {Unconfirmed}");
            if (f.MassModifier is { } mass) row.AddRange(["PROPMODM", N(mass)]);
            if (f.WeightModifier is { } weight) row.AddRange(["PROPMODW", N(weight)]);
            lineAssign.Add([.. row]);
            placed.Add(f.Id, (label, j.Story.Value));
        }
        foreach (var a in model.Areas.OrderBy(a => level[a.Story]).ThenBy(a => a.Label, StringComparer.Ordinal))
        {
            token.ThrowIfCancellationRequested();
            if (a.Role == AreaRole.Opening)
            {
                Lost(At(a), "Opening", Unconfirmed);
                continue;
            }
            var corners = a.Corners.Select(id => points[id]).ToArray();
            var top = corners.MaxBy(p => level[p.Story])!.Story;
            if (a.Story != top) Note(At(a), "Area", ExchangeOutcome.Mapped, $"Assigned to story {top.Value}, its highest corner.");
            string[] shape = [a.IsWall ? E2kSchema.Wall : E2kSchema.Floor, N(corners.Length), .. corners.Select(p => Q(joint[p.Id])),
                .. corners.Select(p => N(level[top] - level[p.Story]))];
            int before = topology.Count;
            string label = Shape(a, "Area", a.IsWall ? "W" : "F", string.Join(' ', shape), top);
            if (topology.Count != before) areaRows.Add(["AREA", Q(label), .. shape]);
            var row = new List<string> { "AREAASSIGN", Q(label), Q(top.Value), "SECTION", Q(ShellName(a)) };
            if (a.Diaphragm != null) row.AddRange(["DIAPH", Q(a.Diaphragm)]);
            if (a.Pier != null) row.AddRange(["PIER", Q(a.Pier)]);
            if (a.Spandrel != null) row.AddRange(["SPANDREL", Q(a.Spandrel)]);
            if (a.LocalAxisDegrees is { } degrees) row.AddRange(["ANG", N(degrees)]);
            if (a.Modifiers.Mass != 1) row.AddRange(["PROPMODM", N(a.Modifiers.Mass)]);
            if (a.Modifiers.Weight != 1) row.AddRange(["PROPMODW", N(a.Modifiers.Weight)]);
            areaAssign.Add([.. row]);
            placed.Add(a.Id, (label, top.Value));
        }

        rows.Section("PROGRAM INFORMATION");
        rows.Add("PROGRAM", Q("ETABS"), "VERSION", Q(E2kSchema.Version));
        rows.Section("CONTROLS");
        rows.Add("UNITS", Q(units.Force), Q(units.Length), Q("C"));
        rows.Section("STORIES - IN SEQUENCE FROM TOP");
        for (int s = stories.Length - 1; s > 0; s--)
        {
            rows.Add("STORY", Q(stories[s].Id.Value), "HEIGHT", Length(stories[s].Elevation - stories[s - 1].Elevation));
        }
        rows.Add("STORY", Q(stories[0].Id.Value), "ELEV", Length(stories[0].Elevation));
        foreach (var s in stories.Where(s => s.IsMaster || s.SimilarTo != null)) Lost(s.Id.Value, "Story", $"Similar-story setting. {Unconfirmed}");
        counts["Stories"] = stories.Length;
        if (!d.Grids.IsDefault)
        {
            E2kGrids.Write(d.Grids, units, rows);
            counts["Grid systems"] = d.Grids.Length;
        }

        var diaphragms = d.Diaphragms.IsDefault
            ? [.. model.Points.Select(p => p.Diaphragm).Concat(model.Areas.Select(a => a.Diaphragm)).OfType<string>()
                .Distinct().Order(StringComparer.Ordinal).Select(name => new DiaphragmDefinition(name))]
            : d.Diaphragms;
        rows.Section("DIAPHRAGM NAMES");
        foreach (var item in diaphragms)
        {
            rows.Add("DIAPHRAGM", Q(item.Name), "TYPE", item.Rigidity == DiaphragmRigidity.Rigid ? "RIGID" : "SEMIRIGID");
        }
        counts["Diaphragms"] = diaphragms.Length;

        rows.Section("MATERIAL PROPERTIES");
        foreach (var m in d.Materials)
        {
            rows.Add("MATERIAL", Q(m.Id.Value), "TYPE", Q(m.Kind.ToString()), "WEIGHTPERVOLUME", N(m.WeightDensity / units.UnitWeight));
            // ETABS saves bar materials as uniaxial, without a Poisson ratio.
            bool uniaxial = (m.Kind is MaterialKind.Rebar or MaterialKind.Tendon) && m.Nu == 0;
            rows.Add(["MATERIAL", Q(m.Id.Value), "SYMTYPE", Q(uniaxial ? "Uniaxial" : "Isotropic"), "E", N(m.E / units.Stress),
                .. uniaxial ? Array.Empty<string>() : ["U", N(m.Nu)]]);
            foreach (var (key, value) in new[] { ("FC", m.Fc), ("FY", m.Fy), ("FU", m.Fu) })
            {
                if (value is { } strength) rows.Add("MATERIAL", Q(m.Id.Value), key, N(strength / units.Stress));
            }
            if (Math.Abs(m.MassDensity - m.WeightDensity / E2kImporter.Gravity) > 1e-9 * Math.Max(1, m.MassDensity))
            {
                Lost(m.Id.Value, "Material", "Mass density. ETABS text carries the weight density only.");
            }
            if (m.Color != null) Lost(m.Id.Value, "Material", $"Display colour. {Unconfirmed}");
        }
        counts["Materials"] = d.Materials.Length;

        void Modifiers(string record, string name, string[] keys, double[] values)
        {
            var changed = keys.Zip(values).Where(x => x.Second != 1).SelectMany(x => new[] { x.First, N(x.Second) }).ToArray();
            if (changed.Length > 0) rows.Add([record, Q(name), .. changed]);
        }
        rows.Section("FRAME SECTIONS");
        void FrameSection(FrameSection section, string name, FrameModifiers extra)
        {
            var m = section.Modifiers ?? new();
            double width, depth;
            double[] scale = [1, 1, 1, 1, 1, 1, 1, 1];
            if (section is RectangleSection r)
            {
                (width, depth) = (r.Width, r.Depth);
            }
            else
            {
                var g = (GeneralSection)section;
                width = depth = Math.Sqrt(g.Area);
                double inertia = g.Area * g.Area / 12;
                double shear = 5d / 6 * g.Area;
                if (g.Behavior != FrameBehavior.Truss) scale = [1, g.As2 / shear, g.As3 / shear, g.J / (g.Area * g.Area * (1d / 3 - 0.21 * (1 - 1d / 12))),
                    g.I22 / inertia, g.I33 / inertia, 1, 1];
                Note(name, "Frame section", ExchangeOutcome.Mapped,
                    g.Behavior == FrameBehavior.Truss ? "Area written as a square." : "General section written as a square with the same area and modifiers that give its other properties.");
            }
            if (section.Behavior == FrameBehavior.Truss)
            {
                Note(name, "Frame section", ExchangeOutcome.Mapped, "Axial-only members written as frames with released end moments and torsion.");
            }
            rows.Add("FRAMESECTION", Q(name), "MATERIAL", Q(section.Material.Value), "SHAPE", Q(E2kSchema.Rectangle),
                "D", Length(depth), "B", Length(width));
            Modifiers("FRAMESECTION", name, E2kSchema.FrameModifiers,
                [.. m.Components().Zip(extra.Components(), scale).Select(x => x.First * x.Second * x.Third)]);
            if (section.Color != null) Lost(name, "Frame section", $"Display colour. {Unconfirmed}");
        }
        foreach (var section in d.FrameSections) FrameSection(section, section.Id.Value, new());
        foreach (var ((source, extra), name) in frameCopies)
        {
            FrameSection(d.FrameSections.Single(s => s.Id.Value == source), name, extra);
        }
        counts["Frame sections"] = d.FrameSections.Length + frameCopies.Count;

        rows.Section("SLAB AND WALL PROPERTIES");
        void ShellSection(ShellSection section, string name, ShellModifiers extra)
        {
            bool wall = section is WallSection;
            rows.Add([ "SHELLPROP", Q(name), "PROPTYPE", Q(wall ? "Wall" : "Slab"), "MATERIAL", Q(section.Material.Value),
                "MODELINGTYPE", Q(section.Modeling.ToString()), .. wall ? Array.Empty<string>() : ["SLABTYPE", Q("Slab")],
                wall ? "WALLTHICKNESS" : "SLABTHICKNESS", Length(section.Thickness)]);
            Modifiers("SHELLPROP", name, E2kSchema.ShellModifiers, extra.Combine(section.Modifiers).Components());
            if (section is DeckSection || section is SlabSection { Kind: not SlabKind.Slab })
            {
                Note(name, "Shell section", ExchangeOutcome.Mapped, "Written as a plain slab with the same material, thickness and behavior.");
            }
            if (section.Distribution == GravityDistribution.OneWay) rows.Add("SHELLPROP", Q(name), "ONEWAYLOADDIST", Q("Yes"));
            else if (section.Distribution != null) Lost(name, "Shell section", $"Gravity distribution {section.Distribution}. {Unconfirmed}");
            if (section.Color != null) Lost(name, "Shell section", $"Display colour. {Unconfirmed}");
        }
        foreach (var section in d.ShellSections) ShellSection(section, section.Id.Value, ShellModifiers.One);
        foreach (var ((source, extra), name) in shellCopies)
        {
            ShellSection(d.ShellSections.Single(s => s.Id.Value == source), name, extra);
        }
        counts["Shell sections"] = d.ShellSections.Length + shellCopies.Count;

        rows.Section("POINT COORDINATES");
        foreach (var ((x, y), label) in plan) rows.Add("POINT", Q(label), Length(x), Length(y));
        counts["Points"] = used.Count;
        rows.Section("LINE CONNECTIVITIES");
        foreach (var row in lineRows) rows.Add(row);
        rows.Section("AREA CONNECTIVITIES");
        foreach (var row in areaRows) rows.Add(row);
        rows.Section("POINT ASSIGNS");
        foreach (var p in used)
        {
            var row = new List<string> { "POINTASSIGN", Q(joint[p.Id]), Q(p.Story.Value) };
            if (p.Restraints != Restraint.Free)
            {
                row.AddRange(["RESTRAINT", Q(string.Join(' ', E2kSchema.Restraints.Where((_, i) => p.Restraints.Components()[i])))]);
            }
            if (p.Diaphragm != null) row.AddRange(["DIAPH", Q(p.Diaphragm)]);
            if (!connected.Contains(p.Id)) row.AddRange(["USERJOINT", Q("Yes")]);
            if (row.Count > 3) rows.Add(row);
            if (p.Springs != null) Lost(At(p), "Point", $"Joint springs. {Unconfirmed}");
            if (p.Mass != null) Lost(At(p), "Point", $"Added joint mass. {Unconfirmed}");
        }
        rows.Section("LINE ASSIGNS");
        foreach (var row in lineAssign) rows.Add(row);
        counts["Frames"] = lineAssign.Count;
        rows.Section("AREA ASSIGNS");
        foreach (var row in areaAssign) rows.Add(row);
        counts["Areas"] = areaAssign.Count;

        rows.Section("LOAD PATTERNS");
        foreach (var p in d.LoadPatterns)
        {
            var (_, type, exact) = E2kSchema.Patterns.Single(x => x.Type == p.Type);
            rows.Add("LOADPATTERN", Q(p.Id.Value), "TYPE", Q(type), "SELFWEIGHT", N(p.SelfWeightMultiplier));
            if (!exact) Note(p.Id.Value, "Load pattern", ExchangeOutcome.Mapped, $"Type {p.Type} written as {type}.");
        }
        counts["Load patterns"] = d.LoadPatterns.Length;
        rows.Section("MASS SOURCE");
        rows.Add("MASSSOURCE", Q(d.MassSource.Name), "ISDEFAULT", Q("Yes"), "INCLUDELATERALMASS", Q("Yes"),
            "INCLUDEVERTICALMASS", Q(d.MassSource.LateralOnly ? "No" : "Yes"), "INCLUDEADDEDMASS", Q("No"),
            "INCLUDEELEMENTS", Q(d.MassSource.IncludeElements ? "Yes" : "No"),
            "INCLUDELOADS", Q(d.MassSource.Loads.IsDefaultOrEmpty ? "No" : "Yes"));
        foreach (var load in d.MassSource.Loads.IsDefault ? [] : d.MassSource.Loads)
        {
            rows.Add("MASSSOURCELOAD", Q(d.MassSource.Name), Q(load.Pattern.Value), N(load.Factor));
        }
        E2kLoadWriter.Write(model, units, rows, placed, counts, Lost);

        foreach (var group in model.Objects().SelectMany(o => o.Groups).Distinct().Order(StringComparer.Ordinal)) Lost(group, "Group", Unconfirmed);
        if (!d.LinkProperties.IsDefault)
        {
            foreach (var link in d.LinkProperties) Lost(link.Name, "Link property", Unconfirmed);
        }
        if (model.Imported?.Input is { SourceRecords.IsDefaultOrEmpty: false } source22)
        {
            Lost($"{source22.SourceRecords.Length} records", "Attached source", "Source records are not passed through yet.");
        }
        rows.Add("END");
        return new(rows.ToString(), new(counts.ToImmutable(), items.ToImmutable()));
    }
}

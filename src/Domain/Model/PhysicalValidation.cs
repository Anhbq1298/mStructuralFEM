using Structural.Core.Diagnostics;
namespace Structural.Core.Domain;

public static class PhysicalValidation
{
    public static ValidationResult Validate(this PhysicalModel model, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        var bag = new DiagnosticBag();
        var document = new ObjectRef("Document", "PhysicalModel");
        var definitions = model.Definitions;
        if (model.Version.Value == Guid.Empty || definitions == null || definitions.Materials.IsDefault ||
            definitions.FrameSections.IsDefault || definitions.ShellSections.IsDefault || definitions.Stories.IsDefault ||
            definitions.LoadPatterns.IsDefault || model.Points.IsDefault || model.Frames.IsDefault || model.Areas.IsDefault)
        {
            bag.Error("MS1200", document, "Missing document version or uninitialized collection.");
            return bag.Result();
        }
        if (model.Imported is { } topology && (topology.Segments.IsDefault || topology.Triangles.IsDefault ||
            topology.Segments.Any(segment => segment == null) || topology.Triangles.Any(triangle => triangle == null)))
        {
            bag.Error("MS1204", document, "Incomplete imported topology.");
        }
        static bool Positive(double number) => double.IsFinite(number) && number > 0;
        static bool Strength(double? value) => value == null || Positive(value.Value);
        static bool Density(double value) => double.IsFinite(value) && value >= 0;
        Dictionary<TKey, T> Index<T, TKey>(IEnumerable<T> items, Func<T, TKey> key, Func<T, string> label)
            where T : class where TKey : notnull
        {
            var map = new Dictionary<TKey, T>();
            foreach (var item in items)
            {
                token.ThrowIfCancellationRequested();
                if (item == null || string.IsNullOrWhiteSpace(label(item)) || !map.TryAdd(key(item), item))
                {
                    bag.Error("MS1200", new(typeof(T).Name, item == null ? "?" : label(item)), "Missing or duplicate definition.");
                }
            }
            return map;
        }
        var materials = Index(definitions.Materials, m => m.Id, m => m.Id.Value);
        var frames = Index(definitions.FrameSections, f => f.Id, f => f.Id.Value);
        var shells = Index(definitions.ShellSections, s => s.Id, s => s.Id.Value);
        var stories = Index(definitions.Stories, s => s.Id, s => s.Id.Value);
        var patterns = Index(definitions.LoadPatterns, p => p.Id, p => p.Id.Value);
        foreach (var m in materials.Values)
        {
            if (!Enum.IsDefined(m.Kind) || !Positive(m.E) || !(m.Nu > -1 && m.Nu < 0.5) ||
                !Density(m.WeightDensity) || !Density(m.MassDensity) || !Strength(m.Fc) || !Strength(m.Fy) || !Strength(m.Fu))
            {
                bag.Error("MS1201", new("Material", m.Id.Value), "Invalid elastic constants, density or strength.");
            }
        }
        foreach (var section in frames.Values)
        {
            bool valid = section switch
            {
                RectangleSection r => Positive(r.Width) && Positive(r.Depth),
                GeneralSection g => Positive(g.Area) && Positive(g.As2) && Positive(g.As3) &&
                    Positive(g.J) && Positive(g.I22) && Positive(g.I33),
                _ => false
            };
            if (!valid || !materials.ContainsKey(section.Material))
            {
                bag.Error("MS1201", new("FrameSection", section.Id.Value), "Invalid dimensions, properties or material reference.");
            }
        }
        foreach (var section in shells.Values)
        {
            var location = new ObjectRef("ShellSection", section.Id.Value);
            if (!materials.ContainsKey(section.Material) || !Positive(section.Thickness) ||
                section is SlabSection slab && !Enum.IsDefined(slab.Kind) ||
                section is DeckSection deck && (!Enum.IsDefined(deck.Kind) || deck.Modeling != ShellModelingType.Membrane))
            {
                bag.Error("MS1201", location, "Invalid shell definition. Decks require membrane behavior.");
            }
            if (section.Modeling is not (ShellModelingType.Membrane or ShellModelingType.ShellThin or ShellModelingType.ShellThick))
            {
                bag.Error("MS1203", location, $"Unsupported shell formulation {section.Modeling}.");
            }
        }
        StoryDefinition? previous = null;
        foreach (var story in stories.Values.OrderBy(s => s.Elevation))
        {
            if (!double.IsFinite(story.Elevation) || !Density(story.Height) ||
                previous != null && (story.Elevation <= previous.Elevation ||
                    Math.Abs(story.Elevation - previous.Elevation - story.Height) > 1e-9) ||
                story.SimilarTo is { } master && (master == story.Id || story.IsMaster ||
                    !stories.TryGetValue(master, out var target) || !target.IsMaster))
            {
                bag.Error("MS1201", new("Story", story.Id.Value), "Invalid elevation, height or master story.");
            }
            previous = story;
        }
        foreach (var pattern in patterns.Values)
        {
            if (!Enum.IsDefined(pattern.Type) || !double.IsFinite(pattern.SelfWeightMultiplier))
            {
                bag.Error("MS1201", new("LoadPattern", pattern.Id.Value), "Invalid type or self-weight multiplier.");
            }
        }
        if (!patterns.TryGetValue(model.GravityPattern, out var gravity) || gravity.SelfWeightMultiplier < 0 ||
            definitions.MassSource is not { IncludeElements: true, LateralOnly: true } source || string.IsNullOrWhiteSpace(source.Name))
        {
            bag.Error("MS1203", document, "Require an assigned nonnegative gravity pattern and lateral element mass.");
        }
        if (definitions.Mesh is { } mesh && !(double.IsFinite(mesh.MaximumSize) && mesh.MaximumSize >= 0.01))
        {
            bag.Error("MS1201", new("Mesh", "Settings"), "The largest element size must be at least 0.01 m.");
        }
        DefinitionRules.Validate(model, bag, token);
        LoadRules.Validate(model, bag, token);
        var ids = new HashSet<ObjectId>();
        var names = new HashSet<(StoryId, string)>();
        var points = new Dictionary<ObjectId, PointObject>();
        var objects = model.Points.Cast<IStructuralObject>().Concat(model.Frames).Concat(model.Areas);
        if (!model.Links.IsDefaultOrEmpty)
        {
            objects = objects.Concat(model.Links);
        }
        foreach (var obj in objects)
        {
            token.ThrowIfCancellationRequested();
            if (obj == null)
            {
                bag.Error("MS1200", document, "Null physical object.");
                continue;
            }
            var at = new ObjectRef(obj is AreaObject shell ? $"{shell.Role}Object" : obj.GetType().Name, obj.Label, obj.Story.Value, obj.Id);
            if (obj.Id.Value == Guid.Empty || !ids.Add(obj.Id) || !stories.ContainsKey(obj.Story) ||
                string.IsNullOrWhiteSpace(obj.Label) || !names.Add((obj.Story, obj.Label)) || obj.Groups.IsDefault)
            {
                bag.Error("MS1200", at, "Invalid identity, story, groups or duplicate label on this story.");
            }
            switch (obj)
            {
                case PointObject point:
                    points.TryAdd(point.Id, point);
                    if (!double.IsFinite(point.Position.Length()) || (point.Restraints & ~Restraint.Fixed) != 0)
                    {
                        bag.Error("MS1202", at, "Invalid position or restraint.");
                    }
                    if (point.Springs is { } springs && springs.Components().Any(k => !Density(k)) ||
                        point.Mass is { } added && added.Components().Any(m => !Density(m)))
                    {
                        bag.Error("MS1202", at, "Joint springs and mass must be finite and nonnegative.");
                    }
                    break;
                case LinkObject link:
                    if (link.I == link.J || !points.ContainsKey(link.I) || !points.ContainsKey(link.J) ||
                        string.IsNullOrWhiteSpace(link.Property))
                    {
                        bag.Error("MS1202", at, "A link requires two distinct point IDs and a property name.");
                    }
                    bag.Error("MS1203", at, "Link analysis is unsupported. Remove the link before solving.");
                    break;
                case FrameObject frame:
                    if (!frames.ContainsKey(frame.Section) || !points.TryGetValue(frame.I, out var start) ||
                        !points.TryGetValue(frame.J, out var end) || (end.Position - start.Position).Length() <= 1e-10 ||
                        frame.RoleOverride is { } role && !Enum.IsDefined(role))
                    {
                        bag.Error("MS1202", at, "Invalid frame endpoints, section or role.");
                    }
                    else if (frame.Assignments is { } assignment)
                    {
                        var error = assignment.Error((end.Position - start.Position).Length(), frames[frame.Section] is GeneralSection);
                        if (model.Imported != null || frame.Factors?.ReleaseI == true)
                        {
                            error = "MS1502 Cannot combine assignments with locked topology or legacy releases.";
                        }
                        if (error != null)
                        {
                            bag.Error(error[..6], at, error[7..]);
                        }
                    }
                    if (!Density(frame.MassModifier ?? 1) || !Density(frame.WeightModifier ?? 1))
                    {
                        bag.Error("MS1202", at, "Mass and weight modifiers must be finite and nonnegative.");
                    }
                    if (frame.Factors is { } f && (!double.IsFinite(f.Angle) || !Positive(f.Axial) ||
                        !Positive(f.Torsion) || !Positive(f.Iy) || !Positive(f.Iz) || !Positive(f.ShearY) || !Positive(f.ShearZ)))
                    {
                        bag.Error("MS1202", at, "Invalid frame angle or stiffness modifier.");
                    }
                    break;
                case AreaObject area:
                    if (area.Role == AreaRole.Opening)
                    {
                        if (area.Section != default || area.Modifiers != ShellModifiers.One || area.LocalAxisDegrees != null ||
                            area.Diaphragm != null || area.Pier != null || area.Spandrel != null || area.Corners.IsDefault ||
                            area.Corners.Length < 3 || area.Corners.Distinct().Count() != area.Corners.Length ||
                            area.Corners.Any(id => !points.ContainsKey(id)) ||
                            !ConvexPlanar(area, points, false) && !ConvexPlanar(area, points, true))
                        {
                            bag.Error("MS1202", at, "An opening needs a convex horizontal or vertical outline and no assignments.");
                        }
                        break;
                    }
                    if (!shells.TryGetValue(area.Section, out var section) ||
                        !Enum.IsDefined(area.Role) || area.IsWall != (section is WallSection) || !ValidModifiers(area.Modifiers) ||
                        area.LocalAxisDegrees is { } degrees && !double.IsFinite(degrees) || area.Corners.IsDefaultOrEmpty || area.Corners.Length < 3 ||
                        area.Corners.Distinct().Count() != area.Corners.Length || area.Corners.Any(id => !points.ContainsKey(id)))
                    {
                        bag.Error("MS1202", at, "Invalid area corners, modifiers or section family.");
                        break;
                    }
                    if (area.IsWall ? area.Diaphragm != null : area.Pier != null || area.Spandrel != null)
                    {
                        bag.Error("MS1202", at, "Assign diaphragms to floors, and pier or spandrel labels to walls.");
                    }
                    if (model.Imported == null && (area.Corners.Length > 4 || !ConvexPlanar(area, points, area.IsWall)))
                    {
                        bag.Error("MS1202", at, "Require a convex planar triangle or quad, horizontal for a floor or vertical for a wall.");
                    }
                    break;
            }
        }
        if (!model.Points.Any(p => p == null) && !model.Areas.Any(a => a == null) &&
            !model.Frames.Any(f => f == null))
        {
            try
            {
                FloorRules.Validate(model, points, token);
            }
            catch (InvalidDataException error)
            {
                bag.Error("MS1601", document, error.Message);
            }
        }
        return bag.Result();
    }

    // Stiffness factors stay positive. Mass and weight can be zero.
    internal static bool ValidModifiers(ShellModifiers? m) => m != null &&
        m.Components().Take(8).All(v => double.IsFinite(v) && v > 0) &&
        double.IsFinite(m.Mass) && m.Mass >= 0 && double.IsFinite(m.Weight) && m.Weight >= 0;

    private static bool ConvexPlanar(AreaObject area, Dictionary<ObjectId, PointObject> points, bool vertical)
    {
        var corners = area.Corners.Select(id => points[id].Position).ToArray();
        var normal = (corners[1] - corners[0]).Cross(corners[2] - corners[0]);
        if (!(normal.Length() > 1e-10))
        {
            return false;
        }
        var unit = normal.Unit();
        if (vertical ? Math.Abs(unit.Z) > Conventions.PanelOrientationTolerance
            : double.Hypot(unit.X, unit.Y) > Conventions.PanelOrientationTolerance)
        {
            return false;
        }
        for (int i = 0; i < corners.Length; i++)
        {
            var a = corners[i];
            var b = corners[(i + 1) % corners.Length];
            var c = corners[(i + 2) % corners.Length];
            if (Math.Abs((a - corners[0]).Dot(unit)) > 1e-9 || (b - a).Cross(c - b).Dot(unit) <= 1e-10)
            {
                return false;
            }
        }
        return true;
    }
}

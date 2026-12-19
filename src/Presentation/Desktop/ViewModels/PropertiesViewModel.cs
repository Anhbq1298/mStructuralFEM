using Structural.Analysis.AnalysisCases;
using Structural.Application.Commands;
using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;

namespace Structural.Hosts.Desktop;

internal sealed class PropertiesViewModel
{
    private readonly List<PropertyField> fields = [];
    public IReadOnlyList<PropertyField> Fields => fields;
    public string Title { get; private set; } = "";
    private readonly Dictionary<string, object> values = [];
    private Func<ImmutableArray<IModelCommand>>? build;

    public void Set(string key, object value) => values[key] = value;
    private T Get<T>(string key)
    {
        var value = values[key];
        if (value is T typed)
        {
            return typed;
        }
        if (typeof(T) == typeof(double) && double.TryParse(value.ToString(), NumberStyles.Float,
            CultureInfo.CurrentCulture, out var number) && double.IsFinite(number))
        {
            return (T)(object)number;
        }
        if (typeof(T) == typeof(int) && int.TryParse(value.ToString(), out var integer))
        {
            return (T)(object)integer;
        }
        throw new InvalidDataException($"Invalid value for {key}.");
    }

    private void Field(string key, string label, object value, Option[]? choices = null)
    {
        fields.Add(new(key, label, value, choices));
        values[key] = value;
    }

    private void Choose(string key, string label, IEnumerable<Option> options, object? current = null)
    {
        var items = options.ToArray();
        if (items.Length == 0)
        {
            throw new InvalidDataException($"Define {label} before drawing.");
        }
        Field(key, label, current ?? items.First().Value, items);
    }

    private void Coordinates(V3 point)
    {
        Field("X", "X (m)", point.X);
        Field("Y", "Y (m)", point.Y);
        Field("Z", "Z (m)", point.Z);
    }

    private V3 Position() => new(Get<double>("X"), Get<double>("Y"), Get<double>("Z"));

    public static PropertiesViewModel Truss(object item)
    {
        var form = new PropertiesViewModel();
        if (item is Joint joint)
        {
            form.Title = $"Joint   {joint.Id}";
            form.Coordinates(new(joint.X, joint.Y, joint.Z));
            form.Field("UX", "Lock UX", joint.UX);
            form.Field("UY", "Lock UY", joint.UY);
            form.Field("UZ", "Lock UZ", joint.UZ);
            form.Field("Fx", "Fx (N)", joint.Fx);
            form.Field("Fy", "Fy (N)", joint.Fy);
            form.Field("Fz", "Fz (N)", joint.Fz);
        }
        else if (item is Bar bar)
        {
            form.Title = $"Bar   {bar.Id}";
            form.Field("I", "Joint I", bar.I);
            form.Field("J", "Joint J", bar.J);
            form.Field("Area", "Area (m²)", bar.Area);
            form.Field("E", "E (Pa)", bar.E);
        }
        return form;
    }

    public (TrussEdit Command, object Selection) TrussCommand(Structure model, object item)
    {
        if (item is Joint joint)
        {
            var p = Position();
            var updated = new Joint(joint.Id, p.X, p.Y, p.Z, Get<bool>("UX"), Get<bool>("UY"), Get<bool>("UZ"),
                Get<double>("Fx"), Get<double>("Fy"), Get<double>("Fz"));
            return (new(model with { Joints = model.Joints.Replace(joint, updated) }), updated);
        }
        var bar = (Bar)item;
        var replacement = new Bar(bar.Id, Get<int>("I"), Get<int>("J"), Get<double>("Area"), Get<double>("E"));
        return (new(model with { Bars = model.Bars.Replace(bar, replacement) }), replacement);
    }

    private static readonly Restraint[] Directions =
        [Restraint.U1, Restraint.U2, Restraint.U3, Restraint.R1, Restraint.R2, Restraint.R3];

    private void PointFields(PointObject? point)
    {
        Coordinates(point?.Position ?? default);
        foreach (var direction in Directions)
        {
            Field(direction.ToString(), $"Lock {direction}", point?.Restraints.HasFlag(direction) == true);
        }
    }

    private Restraint Locks() => Directions.Where(d => Get<bool>(d.ToString()))
        .Aggregate(Restraint.Free, (mask, direction) => mask | direction);

    private void FrameSettings(FrameAssignments settings)
    {
        string[] labels = ["Bottom left", "Bottom center", "Bottom right", "Middle left", "Middle center",
            "Middle right", "Top left", "Top center", "Top right", "Centroid", "Shear center"];
        Choose("Cardinal", "Insertion", labels.Select((name, i) => new Option($"{i + 1} {name}", i + 1)), settings.CardinalPoint);
        Field("OffsetI", "Offset I (m)", settings.Offsets.I);
        Field("OffsetJ", "Offset J (m)", settings.Offsets.J);
        Field("Rigid", "Rigid factor", settings.Offsets.RigidZoneFactor);
        Field("Stations", "Stations", settings.Stations?.Count ?? 2);
        void End(string end, EndFixity fixity)
        {
            string[] components = ["P", "V2", "V3", "T", "M2", "M3"];
            var values = fixity.Components();
            for (int i = 0; i < components.Length; i++)
            {
                string unit = i < 3 ? "N/m" : "Nm/rad";
                Field(end + components[i], $"{end} {components[i]} ({unit})", values[i]?.ToString(CultureInfo.CurrentCulture) ?? "Fixed");
            }
        }
        End("I", settings.Releases.I);
        End("J", settings.Releases.J);
    }

    private FrameAssignments ReadSettings()
    {
        double? Spring(string key) => string.Equals(Get<string>(key).Trim(), "Fixed", StringComparison.OrdinalIgnoreCase)
            ? null : Get<double>(key);
        EndFixity End(string key) => new(Spring(key + "P"), Spring(key + "V2"), Spring(key + "V3"),
            Spring(key + "T"), Spring(key + "M2"), Spring(key + "M3"));
        int count = Get<int>("Stations");
        return new(new(End("I"), End("J")), new(Get<double>("OffsetI"), Get<double>("OffsetJ"), Get<double>("Rigid")),
            Get<int>("Cardinal"), count == 2 ? null : new OutputStations(count));
    }

    private void FrameSection(PhysicalModel model, FrameSectionId? current = null) =>
        Choose("Section", "Frame section", model.Definitions.FrameSections.Select(s => new Option(s.Id.Value, s.Id)), current);

    private void ShellSection(PhysicalModel model, bool wall, ShellSectionId? current = null) =>
        Choose("Section", "Shell section", model.Definitions.ShellSections.Where(s => (s is WallSection) == wall)
            .Select(s => new Option(s.Id.Value, s.Id)), current);

    public static PropertiesViewModel Edit(PhysicalModel model, IStructuralObject obj)
    {
        var form = new PropertiesViewModel { Title = $"{obj.Label}   /   {obj.Story.Value}" };
        switch (obj)
        {
            case PointObject point:
                form.PointFields(point);
                form.build = () => [new MovePoint(point.Id, form.Position(), form.Locks())];
                break;
            case FrameObject frame:
                form.FrameSection(model, frame.Section);
                var f = frame.Factors ?? new FrameFactors();
                form.Choose("Role", "Design role", new[] { "Automatic", "Beam", "Column", "Brace", "Null" }
                    .Select(name => new Option(name, name)), frame.RoleOverride?.ToString() ?? "Automatic");
                form.FrameSettings(frame.Assignments ?? new(f.ReleaseI ? EndReleases.PinnedI : default));
                form.Field("Angle", "Axis angle (rad)", f.Angle);
                form.Field("Axial", "Axial A", f.Axial);
                form.Field("ShearY", "Shear As2", f.ShearY);
                form.Field("ShearZ", "Shear As3", f.ShearZ);
                form.Field("Torsion", "Torsion J", f.Torsion);
                form.Field("Iy", "Bending I22", f.Iy);
                form.Field("Iz", "Bending I33", f.Iz);
                form.build = () =>
                {
                    var role = form.Get<string>("Role");
                    var factors = new FrameFactors(form.Get<double>("Axial"), form.Get<double>("Torsion"),
                        form.Get<double>("Iy"), form.Get<double>("Iz"), form.Get<double>("ShearY"),
                        form.Get<double>("ShearZ"), form.Get<double>("Angle"));
                    return [
                        new AssignSection(frame.Id, form.Get<FrameSectionId>("Section")),
                        new AssignFrameSettings(frame.Id, form.ReadSettings()),
                        new AssignModifiers(frame.Id, factors),
                        new AssignRole(frame.Id, role == "Automatic" ? null : Enum.Parse<FrameRole>(role))
                    ];
                };
                break;
            case AreaObject { Role: AreaRole.Opening }:
                form.build = () => throw new InvalidOperationException("An opening has no editable properties.");
                break;
            case AreaObject area:
                form.ShellSection(model, area.IsWall, area.Section);
                form.Choose("Modeling", "Behavior", new[] { "Use section", "Membrane", "ShellThin", "ShellThick" }
                    .Select(name => new Option(name, name)));
                if (!area.IsWall)
                {
                    form.Field("Diaphragm", "Rigid group", area.Diaphragm ?? "");
                }
                form.Field("Membrane", "Membrane scale", area.MembraneScale);
                form.Field("Bending", "Bending scale", area.BendingScale);
                form.build = () =>
                {
                    string behavior = form.Get<string>("Modeling");
                    var group = !area.IsWall ? form.Get<string>("Diaphragm").Trim() : "";
                    var assign = new AssignAreaBehavior(area.Id, form.Get<ShellSectionId>("Section"),
                            behavior == "Use section" ? null : Enum.Parse<ShellModelingType>(behavior),
                            group.Length == 0 ? null : group);
                    double membrane = form.Get<double>("Membrane");
                    double bending = form.Get<double>("Bending");
                    // Unchanged scales must not overwrite directional modifiers set elsewhere.
                    return membrane == area.MembraneScale && bending == area.BendingScale
                        ? [assign]
                        : [assign, new AssignShellModifiers(area.Id, membrane, bending)];
                };
                break;
        }
        return form;
    }

    public static PropertiesViewModel Draw(PhysicalModel model, string kind)
    {
        var form = new PropertiesViewModel { Title = $"New {kind.ToLowerInvariant()}" };
        form.Field("Label", "Label", "");
        form.Choose("Story", "Story", model.Definitions.Stories.Select(s => new Option(s.Id.Value, s.Id)));
        var id = ObjectId.New();
        string Label() => form.Get<string>("Label").Trim();
        StoryId Story() => form.Get<StoryId>("Story");
        ObjectId Pick(string key) => form.Get<ObjectId>(key);
        if (kind == "Point")
        {
            form.PointFields(null);
            form.build = () => [new AddPoint(new(id, Label(), Story(), form.Position(), form.Locks()))];
            return form;
        }
        var options = model.Points.Select(p => new Option($"{p.Label} · {p.Story.Value}", p.Id)).ToArray();
        form.Choose("I", "Point I", options);
        form.Choose("J", "Point J", options);
        if (kind == "Frame")
        {
            form.FrameSection(model);
            form.build = () => [new DrawFrame(new(id, Label(), Story(), Pick("I"), Pick("J"), form.Get<FrameSectionId>("Section")))];
            return form;
        }
        form.Choose("K", "Point K", options);
        form.Choose("L", "Point L", [new("Triangle", default(ObjectId)), .. options]);
        form.ShellSection(model, kind == "Wall");
        form.build = () =>
        {
            ImmutableArray<ObjectId> corners = [Pick("I"), Pick("J"), Pick("K")];
            if (Pick("L") != default)
            {
                corners = corners.Add(Pick("L"));
            }
            var section = form.Get<ShellSectionId>("Section");
            return kind == "Wall"
                ? [new DrawWall(AreaObject.Wall(id, Label(), Story(), corners, section))]
                : [new DrawFloor(AreaObject.Floor(id, Label(), Story(), corners, section))];
        };
        return form;
    }

    public ImmutableArray<IModelCommand> Commands() =>
        build?.Invoke() ?? throw new InvalidOperationException("No active command.");
}

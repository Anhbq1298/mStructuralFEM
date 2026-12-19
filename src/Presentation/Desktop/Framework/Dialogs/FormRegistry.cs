namespace Structural.Hosts.Desktop;

/// <summary>The index of all forms. Menus are built from it.</summary>
internal static class FormRegistry
{
    public static IReadOnlyList<FormDescriptor> All { get; } =
    [
        Manager("Materials", "Material Properties", DefinitionFamilies.Materials),
        Manager("FrameSections", "Frame Sections", DefinitionFamilies.FrameSections),
        Manager("ShellSections", "Shell Sections", DefinitionFamilies.ShellSections),
        Manager("Diaphragms", "Diaphragms", DefinitionFamilies.Diaphragms),
        Manager("Groups", "Group Definitions", DefinitionFamilies.Groups),
        Manager("LoadPatterns", "Load Patterns", DefinitionFamilies.LoadPatterns),
        Manager("LoadSets", "Shell Uniform Load Sets", DefinitionFamilies.LoadSets),
        Manager("LoadCases", "Load Cases", DefinitionFamilies.LoadCases),
        Manager("Combinations", "Load Combinations", DefinitionFamilies.Combinations),
        new("MassSource", "Mass Source", "Define", () => new MassSourceView(), c => new MassSourceViewModel(c), true),
        new("PDelta", "P-Delta Options", "Define", () => new PDeltaView(), c => new PDeltaViewModel(c), true),
        new("JointRestraints", "Joint Restraints", "Assign/Joint", () => new RestraintsView(), c => new RestraintsViewModel(c), Width: 430),
        new("JointDiaphragm", "Joint Diaphragm", "Assign/Joint", () => new PointDiaphragmView(), c => new PointDiaphragmViewModel(c)),
        new("FrameSection", "Frame Section", "Assign/Frame", () => new FrameSectionView(), c => new FrameSectionViewModel(c)),
        new("FrameAxes", "Frame Local Axes", "Assign/Frame", () => new FrameAxesView(), c => new FrameAxesViewModel(c)),
        new("FrameOffsets", "Frame End Length Offsets", "Assign/Frame", () => new FrameOffsetsView(), c => new FrameOffsetsViewModel(c)),
        new("FrameReleases", "Frame Releases and Partial Fixity", "Assign/Frame", () => new FrameReleasesView(), c => new FrameReleasesViewModel(c), Width: 600),
        new("FrameModifiers", "Frame Property Modifiers", "Assign/Frame", () => new FrameModifiersView(), c => new FrameModifiersViewModel(c), Width: 430),
        new("FrameStations", "Frame Output Stations", "Assign/Frame", () => new FrameStationsView(), c => new FrameStationsViewModel(c)),
        new("ShellSection", "Shell Section", "Assign/Shell", () => new ShellSectionView(), c => new ShellSectionViewModel(c)),
        new("ShellModifiers", "Shell Stiffness Modifiers", "Assign/Shell", () => new ShellModifiersView(), c => new ShellModifiersViewModel(c), Width: 430),
        new("ShellDiaphragm", "Shell Diaphragm", "Assign/Shell", () => new ShellDiaphragmView(), c => new ShellDiaphragmViewModel(c)),
        new("PierLabel", "Pier Label", "Assign/Shell", () => new PierLabelView(), c => new PierLabelViewModel(c)),
        new("SpandrelLabel", "Spandrel Label", "Assign/Shell", () => new SpandrelLabelView(), c => new SpandrelLabelViewModel(c)),
        new("JointForce", "Joint Forces", "Assign/Joint Loads", () => new PointForceView(), c => new PointForceViewModel(c), Width: 440),
        new("FramePointLoad", "Frame Point Loads", "Assign/Frame Loads", () => new FrameConcentratedLoadView(), c => new FrameConcentratedLoadViewModel(c), Width: 440),
        new("FrameDistributedLoad", "Frame Distributed Loads", "Assign/Frame Loads", () => new FrameDistributedLoadView(), c => new FrameDistributedLoadViewModel(c), Width: 440),
        new("ShellUniformLoad", "Shell Uniform Load", "Assign/Shell Loads", () => new ShellUniformLoadView(), c => new ShellUniformLoadViewModel(c)),
        new("ShellLoadSet", "Shell Uniform Load Set", "Assign/Shell Loads", () => new ShellLoadSetView(), c => new ShellLoadSetViewModel(c))
    ];

    private static FormDescriptor Manager(string id, string title, DefinitionFamily family) =>
        new(id, title, "Define", () => new DefinitionManagerView(), c => new DefinitionManagerViewModel(c, family), true, 480);
}

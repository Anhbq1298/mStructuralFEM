using Structural.Core.Domain;

namespace Structural.Application.Commands;

/// <summary>Turns the automatic mesh on, changes it, or turns it off with null.</summary>
public sealed record DefineMesh(MeshSettings? Value) : DefinitionCommand
{
    public override string Name => nameof(DefineMesh);
    protected override PhysicalModel Change(PhysicalModel d) => d with { Definitions = d.Definitions with { Mesh = Value } };
}

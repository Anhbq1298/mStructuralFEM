using Structural.Core.Domain;

namespace Structural.Analysis.Meshing;

/// <summary>A mesh node on a supported edge. It takes this share of the movement of a joint at one end.</summary>
internal readonly record struct HeldNode(int Node, int Joint, double Share, Restraint Restraints);

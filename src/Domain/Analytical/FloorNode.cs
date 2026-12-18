namespace Structural.Core.Domain;

public record FloorNode(string Point, string Story, V3 Position, int Restraints = 0);

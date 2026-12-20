namespace Structural.Core.Domain;

public sealed record DiaphragmDefinition(string Name, DiaphragmRigidity Rigidity = DiaphragmRigidity.Rigid);

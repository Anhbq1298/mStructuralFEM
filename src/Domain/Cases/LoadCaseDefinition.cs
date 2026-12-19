using System.Collections.Immutable;

namespace Structural.Core.Domain;

public sealed record LoadCaseDefinition(string Name, CaseStiffness Stiffness, ImmutableArray<ICaseLoad> Loads, ICaseOptions Options);

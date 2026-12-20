using Structural.Core.Domain;

namespace Structural.Application.Files;

/// <summary>A model read from a file. Without a destination the first save asks for a name.</summary>
public sealed record OpenedModel(PhysicalModel Model, string Name, string? Destination);

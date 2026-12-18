using Structural.Core.Diagnostics;

namespace Structural.Core.Domain;

public sealed record ImportedTriangle(string Label, ObjectId Owner, ObjectId I, ObjectId J, ObjectId K);

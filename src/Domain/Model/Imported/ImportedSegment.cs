using Structural.Core.Diagnostics;

namespace Structural.Core.Domain;

public sealed record ImportedSegment(string Label, ObjectId Owner, ObjectId I, ObjectId J, FrameFactors? Factors);

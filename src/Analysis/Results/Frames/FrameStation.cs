using Structural.Core.Domain;

namespace Structural.Analysis.Results;

public sealed record FrameStation(MemberId Owner, string Element, double Station,
    double P, double V2, double V3, double T, double M2, double M3);

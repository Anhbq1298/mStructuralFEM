using Structural.Core.Diagnostics;

namespace Structural.Core.Domain;

/// <summary>Global force (N) and moment about Z (N m) on one diaphragm at one story. X and Y apply to a user point.</summary>
public sealed record DiaphragmLoad(ObjectId Id, string Diaphragm, StoryId Story, LoadPatternId Pattern, double FX, double FY, double MZ,
    DiaphragmLoadPoint Point = DiaphragmLoadPoint.CentreOfMass, double X = 0, double Y = 0);

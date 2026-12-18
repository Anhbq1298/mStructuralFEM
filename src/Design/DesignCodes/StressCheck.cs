using Structural.Analysis.Results;
using Structural.Core.Domain;
namespace Structural.Design.DesignCodes;

public record StressCheck(string Frame, string End, double PeakNormalPa, double Ratio);

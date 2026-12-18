using Structural.Core.Domain;
namespace Structural.Analysis.Results;

public record StoryStability(double GravityFactor, double[] Shape, double Residual);

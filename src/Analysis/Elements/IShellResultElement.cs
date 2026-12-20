namespace Structural.Analysis.Elements;

/// <summary>An element that reports shell forces per metre.</summary>
public interface IShellResultElement
{
    ShellForces Forces(double[] displacement);
}

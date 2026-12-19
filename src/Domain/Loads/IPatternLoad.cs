namespace Structural.Core.Domain;

public interface IPatternLoad : IObjectLoad
{
    LoadPatternId Pattern { get; }
}

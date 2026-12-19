namespace Structural.Core.Domain;

/// <summary>Data of one finite element. The element catalog finds the formulation from the type of the record.</summary>
public interface IAnalyticalElement
{
    string Id { get; }
}

using System.Text.Json.Serialization;

namespace Structural.Core.Domain;

[JsonDerivedType(typeof(PatternCaseLoad), "Pattern")]
[JsonDerivedType(typeof(AccelerationCaseLoad), "Acceleration")]
public interface ICaseLoad
{
    double Factor { get; }
}

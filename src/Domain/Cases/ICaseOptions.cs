using System.Text.Json.Serialization;

namespace Structural.Core.Domain;

/// <summary>Options of one case kind. The type of the record is the kind.</summary>
[JsonDerivedType(typeof(LinearStaticOptions), "LinearStatic")]
[JsonDerivedType(typeof(ModalOptions), "Modal")]
[JsonDerivedType(typeof(NonlinearStaticOptions), "NonlinearStatic")]
[JsonDerivedType(typeof(BucklingOptions), "Buckling")]
[JsonDerivedType(typeof(ResponseSpectrumOptions), "ResponseSpectrum")]
public interface ICaseOptions;

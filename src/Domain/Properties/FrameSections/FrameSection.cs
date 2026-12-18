using System.Text.Json.Serialization;

namespace Structural.Core.Domain;

[JsonDerivedType(typeof(RectangleSection), "Rectangle")]
[JsonDerivedType(typeof(GeneralSection), "General")]
public abstract record FrameSection(FrameSectionId Id, MaterialId Material);

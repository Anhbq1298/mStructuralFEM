using System.Text.Json.Serialization;

namespace Structural.Core.Domain;

[JsonDerivedType(typeof(SlabSection), "Slab")]
[JsonDerivedType(typeof(DeckSection), "Deck")]
[JsonDerivedType(typeof(WallSection), "Wall")]
public abstract record ShellSection(ShellSectionId Id, MaterialId Material, double Thickness, ShellModelingType Modeling);

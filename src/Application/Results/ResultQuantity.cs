namespace Structural.Application.Results;

/// <summary>What a column holds, so that a reader can convert it. Values are SI, with rotations in radians.</summary>
public enum ResultQuantity { Text, Number, Percent, Seconds, Hertz, Length, Angle, Force, Moment, ForcePerLength, MomentPerLength }

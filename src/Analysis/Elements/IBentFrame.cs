using Structural.Core.Domain;

namespace Structural.Analysis.Elements;

/// <summary>A frame element that can say where its axis moves between its nodes.</summary>
public interface IBentFrame
{
    /// <summary>Movement of a section across the axis, relative to the first node, in local axes. The flexible part is taken as straight.</summary>
    V3 Offset(double distance, double[] displacement);
}

namespace Structural.Analysis.Elements;

/// <summary>Shape functions and the tangent vectors (Xx, Yx) along xi and (Xe, Ye) along eta at one point.</summary>
internal readonly record struct QuadPoint(double[] N, double Xx, double Yx, double Xe, double Ye)
{
    public double Det => Xx * Ye - Xe * Yx;

    /// <summary>Cartesian derivatives of a function from its natural derivatives.</summary>
    public (double X, double Y) Gradient(double dXi, double dEta) =>
        ((Ye * dXi - Yx * dEta) / Det, (Xx * dEta - Xe * dXi) / Det);
}

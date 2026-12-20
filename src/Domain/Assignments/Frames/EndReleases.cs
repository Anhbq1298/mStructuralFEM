namespace Structural.Core.Domain;

public readonly record struct EndReleases(EndFixity I = default, EndFixity J = default)
{
    public static EndReleases PinnedI => new(new(M2: 0, M3: 0));
    /// <summary>End moments and torsion released, so only axial force is left without loads along the member.</summary>
    public static EndReleases Truss => new(new(T: 0, M2: 0, M3: 0), new(M2: 0, M3: 0));

    public bool Unstable()
    {
        static bool Plane(double? vi, double? vj, double? mi, double? mj) =>
            vi == 0 && vj == 0 || (vi == 0 || vj == 0) && mi == 0 && mj == 0;

        return I.P == 0 && J.P == 0 || I.T == 0 && J.T == 0 ||
            Plane(I.V2, J.V2, I.M3, J.M3) || Plane(I.V3, J.V3, I.M2, J.M2);
    }
}

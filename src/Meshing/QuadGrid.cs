namespace Structural.Analysis.Meshing;

/// <summary>Structured grid in a region with four straight sides.</summary>
internal static class QuadGrid
{
    /// <summary>Places inner nodes where the lines between opposite nodes cross. That never folds. Both pairs run the same way.</summary>
    public static P2[,] Between(P2[] bottom, P2[] right, P2[] top, P2[] left)
    {
        int n = bottom.Length - 1;
        int m = left.Length - 1;
        var grid = new P2[n + 1, m + 1];
        for (int i = 0; i <= n; i++) (grid[i, 0], grid[i, m]) = (bottom[i], top[i]);
        for (int j = 0; j <= m; j++) (grid[0, j], grid[n, j]) = (left[j], right[j]);
        for (int j = 1; j < m; j++)
        for (int i = 1; i < n; i++)
        {
            var u = top[i] - bottom[i];
            var v = right[j] - left[j];
            grid[i, j] = bottom[i] + u * ((left[j] - bottom[i]).Cross(v) / u.Cross(v));
        }
        return grid;
    }
}

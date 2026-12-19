using Structural.Core.Numerics;
using Xunit;

namespace Verification;

/// <summary>The reordered factorization against closed forms and the factorization in given order.</summary>
public sealed class FactorChecks
{
    // Grid of springs with both ends of each line held. Its eigenvalues are known.
    private static Sparse Grid(int nx, int ny, int nz, double shift = 0)
    {
        var k = new Sparse(nx * ny * nz);
        int At(int x, int y, int z) => (z * ny + y) * nx + x;
        for (int z = 0; z < nz; z++)
        for (int y = 0; y < ny; y++)
        for (int x = 0; x < nx; x++)
        {
            k.Add(At(x, y, z), At(x, y, z), 6 + shift);
            if (x > 0) k.Add(At(x, y, z), At(x - 1, y, z), -1);
            if (y > 0) k.Add(At(x, y, z), At(x, y - 1, z), -1);
            if (z > 0) k.Add(At(x, y, z), At(x, y, z - 1), -1);
        }
        return k;
    }

    [Fact]
    public void EigenvectorOfAGridIsSolvedExactly()
    {
        const int nx = 17, ny = 13, nz = 11;
        double S(int i, int n) => Math.Sin(Math.PI * (i + 1) / (n + 1));
        double lambda = 6 - 2 * (Math.Cos(Math.PI / (nx + 1)) + Math.Cos(Math.PI / (ny + 1)) + Math.Cos(Math.PI / (nz + 1)));
        var v = Enumerable.Range(0, nx * ny * nz).Select(i => S(i % nx, nx) * S(i / nx % ny, ny) * S(i / nx / ny, nz)).ToArray();
        var x = Grid(nx, ny, nz).FactorizeReduced().Solve(v);
        Assert.All(v.Zip(x), p => Assert.Equal(p.First / lambda, p.Second, 1e-11));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void RandomSystemsAgreeWithTheGivenOrder(int seed)
    {
        var random = new Random(seed);
        int n = 400;
        var k = new Sparse(n);
        // Stiffness like terms between random pairs, in several separate groups.
        for (int e = 0; e < 900; e++)
        {
            int a = random.Next(n), b = a / 100 * 100 + random.Next(100);
            double s = Math.Pow(10, random.NextDouble() * 4);
            if (a == b) continue;
            k.Add(a, a, s);
            k.Add(b, b, s);
            k.Add(a, b, -s);
        }
        for (int i = 0; i < n; i++) k.Add(i, i, 1);
        var f = Enumerable.Range(0, n).Select(_ => random.NextDouble() - 0.5).ToArray();
        Assert.All(k.Factorize().Solve(f).Zip(k.FactorizeReduced().Solve(f)), p => Assert.Equal(p.First, p.Second, 1e-9));
    }

    [Fact]
    public void ResultDoesNotDependOnThreads()
    {
        var f = Enumerable.Range(0, 20 * 20 * 12).Select(i => Math.Sin(i)).ToArray();
        Assert.Equal(Grid(20, 20, 12).FactorizeReduced(1).Solve(f), Grid(20, 20, 12).FactorizeReduced(8).Solve(f));
    }

    [Fact]
    public void TermsThatCancelDoNotDisturbTheFactor()
    {
        var k = Grid(12, 12, 1);
        for (int i = 0; i + 40 < 144; i += 3)
        {
            k.Add(i, i + 40, 0.5);
            k.Add(i, i + 40, -0.5);
        }
        var f = Enumerable.Range(0, 144).Select(i => Math.Cos(i)).ToArray();
        Assert.All(Grid(12, 12, 1).Factorize().Solve(f).Zip(k.FactorizeReduced(4).Solve(f)), p => Assert.Equal(p.First, p.Second, 1e-12));
    }

    [Fact]
    public void ReorderingKeepsTheFactorSmall()
    {
        // In the given order a 60 by 60 grid fills its whole band, 60 entries in each of 3600 columns.
        Assert.InRange(Grid(60, 60, 1).FactorizeReduced().Entries, 3600, 160_000);
    }

    [Fact]
    public void SingularSystemNamesItsEquationAndStops()
    {
        // Two springs in a row without a support.
        var k = new Sparse(3);
        k.Add(0, 0, 1);
        k.Add(0, 1, -1);
        k.Add(1, 1, 2);
        k.Add(1, 2, -1);
        k.Add(2, 2, 1);
        Assert.Contains("Unstable equation", Assert.Throws<ArithmeticException>(() => k.FactorizeReduced()).Message);
        Assert.Throws<OperationCanceledException>(() => Grid(9, 9, 9).FactorizeReduced(2, new CancellationToken(true)));
    }
}

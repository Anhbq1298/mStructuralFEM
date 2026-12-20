using Structural.Core.Numerics;
using Xunit;

public class Checks
{
    [Fact]
    public void Reuse()
    {
        var a = new Sparse(2);
        a.Add(0, 0, 2);
        a.Add(1, 0, -1);
        a.Add(1, 1, 1);
        var l = a.Factorize();
        Assert.Equal(new double[] { 1, 2 }, l.Solve([0, 1]));
        Assert.Equal(new double[] { 2, 2 }, l.Solve([2, 0]));
    }
}

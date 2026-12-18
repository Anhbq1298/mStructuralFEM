namespace Verification;

internal static class TestHost
{
    // The optional xUnit report destination is supplied by the process launching the tests.
#pragma warning disable RS0030
    internal static string? ReportPath => Environment.GetEnvironmentVariable("MSTRUCT_REPORT");
#pragma warning restore RS0030
}

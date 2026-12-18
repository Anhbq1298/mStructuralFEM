namespace Structural.Core.Diagnostics;

public sealed class DiagnosticBag
{
    private readonly List<Diagnostic> items = [];

    public void Error(string code, ObjectRef location, string message) =>
        items.Add(new(code, Severity.Error, location, message));

    public void Add(Diagnostic diagnostic) => items.Add(diagnostic);

    public ValidationResult Result() => new([.. items]);
}

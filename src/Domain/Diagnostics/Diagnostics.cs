using System.Collections.Immutable;

namespace Structural.Core.Diagnostics;

public readonly record struct ObjectId(Guid Value)
{
    public static ObjectId New() => new(Guid.NewGuid());
}

public readonly record struct DocVersion(Guid Value)
{
    public static DocVersion New() => new(Guid.NewGuid());
}

public enum Severity { Info, Warning, Error }

public readonly record struct ObjectRef(string Kind, string Label, string Story = "", ObjectId? Id = null);

public sealed record Diagnostic(string Code, Severity Severity, ObjectRef ObjectRef, string Message)
{
    public string Code { get; } = Code is ['M', 'S', >= '0' and <= '9', >= '0' and <= '9', >= '0' and <= '9', >= '0' and <= '9']
        ? Code
        : throw new ArgumentException("A diagnostic code must be MS followed by four digits.", nameof(Code));

    public override string ToString() => $"{Code} {Severity} {ObjectRef.Kind} {ObjectRef.Label} {ObjectRef.Story}: {Message}";
}

public sealed record ValidationResult(ImmutableArray<Diagnostic> Diagnostics)
{
    public bool IsValid => !Diagnostics.Any(d => d.Severity == Severity.Error);

    public void ThrowIfInvalid()
    {
        if (!IsValid)
        {
            throw new InvalidDataException(string.Join(Environment.NewLine, Diagnostics.Where(d => d.Severity == Severity.Error)));
        }
    }
}

public sealed class DiagnosticBag
{
    private readonly List<Diagnostic> items = [];

    public void Error(string code, ObjectRef location, string message) =>
        items.Add(new(code, Severity.Error, location, message));

    public void Add(Diagnostic diagnostic) => items.Add(diagnostic);

    public ValidationResult Result() => new([.. items]);
}

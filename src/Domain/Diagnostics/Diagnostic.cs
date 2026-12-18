namespace Structural.Core.Diagnostics;

public sealed record Diagnostic(string Code, Severity Severity, ObjectRef ObjectRef, string Message)
{
    public string Code { get; } = Code is ['M', 'S', >= '0' and <= '9', >= '0' and <= '9', >= '0' and <= '9', >= '0' and <= '9']
        ? Code
        : throw new ArgumentException("A diagnostic code must be MS followed by four digits.", nameof(Code));

    public override string ToString() => $"{Code} {Severity} {ObjectRef.Kind} {ObjectRef.Label} {ObjectRef.Story}: {Message}";
}

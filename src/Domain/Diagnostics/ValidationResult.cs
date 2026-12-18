using System.Collections.Immutable;

namespace Structural.Core.Diagnostics;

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

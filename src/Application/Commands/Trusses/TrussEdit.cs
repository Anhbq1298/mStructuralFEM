using Structural.Core.Diagnostics;
using Structural.Core.Domain;

namespace Structural.Application.Commands;

public sealed record TrussEdit(Structure Replacement) : IModelCommand<Structure>
{
    public string Name => nameof(TrussEdit);

    public ValidationResult Validate(Structure document, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        try
        {
            Replacement.Check();
            return new([]);
        }
        catch (Exception ex) when (ex is InvalidDataException or ArgumentException)
        {
            return new([new("MS1300", Severity.Error, new("Truss", Name), ex.Message)]);
        }
    }

    public Structure Apply(Structure document, CancellationToken token = default)
    {
        Validate(document, token).ThrowIfInvalid();
        return Replacement;
    }
}

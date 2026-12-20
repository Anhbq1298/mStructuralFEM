using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Application.Commands;

public abstract record ModelCommand : IModelCommand
{
    public abstract ObjectId Target { get; }
    public abstract string Name { get; }
    protected abstract PhysicalModel Change(PhysicalModel document);

    protected T Find<T>(ImmutableArray<T> items) where T : class, IStructuralObject =>
        items.FirstOrDefault(item => item.Id == Target) ?? throw new InvalidDataException($"Missing {typeof(T).Name}.");

    internal (PhysicalModel Candidate, ValidationResult Validation) Prepare(PhysicalModel document, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        try
        {
            if (document.Imported != null)
            {
                throw new InvalidDataException("Imported topology is locked. Regenerate the source preparation.");
            }
            var candidate = Change(document);
            var validation = candidate.Validate(token);
            return (candidate, validation);
        }
        catch (InvalidDataException error)
        {
            var location = new ObjectRef("Command", Name, Id: Target);
            return (document, new([new("MS1300", Severity.Error, location, error.Message)]));
        }
    }

    public ValidationResult Validate(PhysicalModel document, CancellationToken token = default) =>
        Prepare(document, token).Validation;

    /// <summary>Makes the change without checking the whole model. Only a batch that checks its last state may use it.</summary>
    internal PhysicalModel ApplyUnchecked(PhysicalModel document, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        try
        {
            if (document.Imported != null) throw new InvalidDataException("Imported topology is locked. Regenerate the source preparation.");
            return Change(document);
        }
        catch (InvalidDataException error)
        {
            throw new InvalidDataException(new ValidationResult([new("MS1300", Severity.Error, new("Command", Name, Id: Target), error.Message)]).Diagnostics[0].ToString(), error);
        }
    }

    public PhysicalModel Apply(PhysicalModel document, CancellationToken token = default)
    {
        var (candidate, validation) = Prepare(document, token);
        validation.ThrowIfInvalid();
        return candidate with { Version = DocVersion.New() };
    }
}

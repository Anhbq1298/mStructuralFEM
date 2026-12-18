using Structural.Core.Diagnostics;
using Structural.Core.Domain;

namespace Structural.Application.Commands;

public interface IModelCommand<TDocument>
{
    string Name { get; }
    ValidationResult Validate(TDocument document, CancellationToken token = default);
    TDocument Apply(TDocument document, CancellationToken token = default);
}

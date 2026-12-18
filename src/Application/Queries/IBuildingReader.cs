using Structural.Core.Domain;

namespace Structural.Application.Queries;

public interface IBuildingReader
{
    Building Load(string path, CancellationToken token);
}

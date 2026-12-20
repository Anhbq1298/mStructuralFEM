using Structural.Analysis.Meshing;
using Structural.Application.Queries;
using Structural.Core.Domain;

namespace Structural.Application.Interop;

public sealed class BuildingReader : IBuildingReader
{
    public Building Load(string path, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (path.EndsWith(".mstructural", StringComparison.OrdinalIgnoreCase))
        {
            return NativeBuilding.Read(path, token);
        }
        if (path.EndsWith(".mstruct", StringComparison.OrdinalIgnoreCase)) return Meshing.Build(TrussFile.Read(path), token);
        return BuildingText.Parse(Lines());

        IEnumerable<string> Lines()
        {
            foreach (var line in File.ReadLines(path))
            {
                token.ThrowIfCancellationRequested();
                yield return line;
            }
        }
    }
}

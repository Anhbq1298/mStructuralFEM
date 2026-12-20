using Structural.Analysis.AnalysisCases;
using Structural.Application.Files;
using Structural.Application.Interop;
using Structural.Application.Queries;

namespace Structural.Hosts.Desktop;

internal static class EditorFactory
{
    public static EditorViewModel Create(EditorStart start, IBuildingSolver solver, IEditorWindows windows,
        IRecoveryCopy? recovery = null, IModelStore? store = null, IBuildingReader? reader = null) =>
        new(start, solver, windows, new ModelDocuments(store ?? new ModelStore()),
            new StudyQuery(reader ?? new BuildingReader(), solver), recovery);
}

using Structural.Analysis.AnalysisCases;
using Structural.Analysis.Meshing;
using Structural.Analysis.Results;
using Structural.Application.Commands;
using Structural.Core.Diagnostics;

namespace Structural.Application.Sessions;

public sealed record VersionedStudy(DocVersion Version, Study Study);

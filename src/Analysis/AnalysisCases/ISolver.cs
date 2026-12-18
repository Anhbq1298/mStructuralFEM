using Structural.Analysis.Results;
using Structural.Core.Domain;
using Structural.Core.Numerics;
namespace Structural.Analysis.AnalysisCases;

public interface ISolver { Result Solve(Structure model, CancellationToken token = default); }

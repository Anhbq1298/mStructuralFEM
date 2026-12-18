using Structural.Analysis.Results;
using Structural.Core.Domain;
namespace Structural.Analysis.AnalysisCases;

public interface ISolver { Result Solve(Structure model, CancellationToken token = default); }

using Structural.Analysis.AnalysisCases;
using Structural.Application.Queries;
using System.Globalization;

namespace Structural.Hosts.Cli;

/// <summary>Solves an old truss file as any other model, and keeps the result layout of that format.</summary>
internal static class TrussReport
{
    public static object Run(string path)
    {
        var model = BuildingStudy.Load(path);
        var response = CaseFactory.Study(model, 0, Tangent.Elastic).Execute(new BuildingAnalysis(), model, default).Response;
        static double[] Three(IEnumerable<double> six) => [.. six.Where((_, i) => i % 6 < 3)];
        static int Number(string label) => int.Parse(label, CultureInfo.InvariantCulture);
        return new
        {
            Units = "m, N",
            Joints = model.Nodes.Select(n => Number(n.Point)),
            Bars = model.Frames.Select(f => Number(f.Id.Split('@')[0][1..])),
            result = new
            {
                Displacement = Three(response.U),
                Reaction = Three(response.Reactions),
                Axial = response.Actions.Select(a => a.Local[6]).ToArray(),
                MaxResidual = response.ResidualN
            }
        };
    }
}

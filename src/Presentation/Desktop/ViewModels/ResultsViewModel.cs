using Structural.Analysis.Results;
using Structural.Application.Sessions;
using Structural.Core.Domain;
using Structural.Hosts.Viewport;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Messaging;

namespace Structural.Hosts.Desktop;

internal sealed partial class ResultsViewModel : ObservableObject
{
    [ObservableProperty] private string summary = "No analysis for this revision";
    public void Refresh(VersionedStudy? output)
    {
        if (output == null)
        {
            Summary = "No analysis for this revision";
            return;
        }
        var result = output.Study.Result;
        const int vertical = 2;
        string period = result.Modes.Length == 0 ? "" : $"    ·    T1  {result.Modes.First().Period:F4} s";
        Summary = $"Base FZ  {result.Base[vertical] / 1000:N3} kN{period}    ·    Residual  {result.ResidualN:G3} N";
    }
}

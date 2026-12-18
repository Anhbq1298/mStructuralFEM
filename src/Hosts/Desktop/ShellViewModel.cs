using Structural.Analysis.Results;
using Structural.Core.Domain;
using CommunityToolkit.Mvvm.ComponentModel;
namespace Structural.Hosts.Desktop;

public partial class ShellViewModel : ObservableObject
{
    [ObservableProperty] private string status = "";
    [ObservableProperty] private string report = "";
    public void Display(Structure model, Result result) => Report = ResultsViewModel.FormatTruss(model, result);
}

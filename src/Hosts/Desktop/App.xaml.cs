using Structural.Analysis.AnalysisCases;
using Structural.Application.Queries;
using Structural.Application.Sessions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System.Windows;
namespace Structural.Hosts.Desktop;

public partial class App : System.Windows.Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var services = new ServiceCollection().AddLogging(b => b.AddDebug()).AddSingleton<ISolver, Truss>().AddSingleton<Workspace>().AddSingleton<IBuildingSolver, BuildingAnalysis>().AddSingleton<BuildingStudy>().AddSingleton<Shell>().BuildServiceProvider();
        services.GetRequiredService<Shell>().Show();
    }
}

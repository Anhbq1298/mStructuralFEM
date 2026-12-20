using CommunityToolkit.Mvvm.ComponentModel;
using Structural.Core.Domain;

namespace Structural.Hosts.Viewport;

public sealed partial class ViewportDisplay : ObservableObject
{
    [ObservableProperty] public partial bool ShowGrid { get; set; } = true;
    [ObservableProperty] public partial bool ShowJoints { get; set; } = true;
    [ObservableProperty] public partial bool ShowDimensions { get; set; }
    [ObservableProperty] public partial StoryId? Level { get; set; }
    [ObservableProperty] public partial ColorMode ColorBy { get; set; }
}

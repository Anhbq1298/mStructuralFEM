using CommunityToolkit.Mvvm.ComponentModel;
namespace Structural;

public partial class ShellViewModel : ObservableObject
{
    [ObservableProperty] private string status = "";
    [ObservableProperty] private string report = "";
    public void Display(Structure m, Result r)
    {
        Report = $"Free DOF residual   {r.MaxResidual:G3} N     |     Axial forces (N)    + tension\n" +
        string.Join("     ", m.Bars.Select((b, i) => $"B{b.Id}   {r.Axial[i]:G6}")) +
        "\nJoint       UX / UY / UZ (m)                         RX / RY / RZ reactions (N)\n" +
        string.Join("\n", m.Joints.Select((j, i) => $"{j.Id,-7} {string.Join("  ", r.Displacement.Skip(i * 3).Take(3).Select(x => x.ToString("G6"))),-42} {string.Join("  ", r.Reaction.Skip(i * 3).Take(3).Select(x => x.ToString("G6")))}"));
    }
}

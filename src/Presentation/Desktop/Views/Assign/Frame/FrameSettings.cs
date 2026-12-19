using Structural.Core.Domain;

namespace Structural.Hosts.Desktop;

internal static class FrameSettings
{
    /// <summary>The assignments of a frame, with the older single release flag included.</summary>
    public static FrameAssignments Of(FrameObject frame) =>
        frame.Assignments ?? new(frame.Factors?.ReleaseI == true ? EndReleases.PinnedI : default);
}

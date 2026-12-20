using Structural.Analysis.Results;

namespace Structural.Hosts.Desktop;

internal sealed class StudyResultsViewModel(Study study)
{
    public System.Collections.IEnumerable Modes { get; } = study.Result.Modes.Select((m, i) => new { Mode = i + 1, Seconds = m.Period.ToString("F7"), Hz = (1 / m.Period).ToString("F3"), UX_pct = m.Participation[0].ToString("F4"), UY_pct = m.Participation[1].ToString("F4"), RZ_pct = m.Participation[2].ToString("F4") }).ToList();
    public int SelectedIndex { get; private set; } = -1;
    public string Caption => SelectedIndex < 0 ? "Displacement"
        : $"Mode {SelectedIndex + 1}     /     {study.Result.Modes[SelectedIndex].Period:F6} s";

    public void Select(int index)
    {
        if (index < -1 || index >= study.Result.Modes.Length) throw new ArgumentOutOfRangeException(nameof(index));
        SelectedIndex = index;
    }
}

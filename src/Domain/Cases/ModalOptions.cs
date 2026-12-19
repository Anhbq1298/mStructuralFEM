namespace Structural.Core.Domain;

/// <summary>Frequencies in Hz.</summary>
public sealed record ModalOptions(int MaximumModes, int MinimumModes = 1, ModalMethod Method = ModalMethod.Eigen, double ShiftHz = 0,
    double CutoffHz = 0, double Tolerance = 1e-9, bool AutomaticShift = true) : ICaseOptions;

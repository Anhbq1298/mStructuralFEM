using Structural.Core.Domain;

namespace Structural.Analysis.Results;

public sealed record ShellResult(MemberId Owner, string Element, double F11, double F22, double F12,
    double M11, double M22, double M12, double V13, double V23);

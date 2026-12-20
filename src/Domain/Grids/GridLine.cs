namespace Structural.Core.Domain;

public sealed record GridLine(string Label, GridAxis Axis, double Ordinate, bool Visible = true, bool BubbleAtEnd = true);

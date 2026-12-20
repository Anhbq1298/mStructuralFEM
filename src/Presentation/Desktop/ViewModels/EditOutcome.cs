namespace Structural.Hosts.Desktop;

internal readonly record struct EditOutcome(EditOutcome.State Result, string? Message = null)
{
    internal enum State { Rejected, Cancelled, Committed, RefreshFailed }
}

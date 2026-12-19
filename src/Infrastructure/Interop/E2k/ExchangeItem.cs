namespace Structural.Application.Interop.E2k;

public sealed record ExchangeItem(string Item, string Kind, ExchangeOutcome Outcome, string Note);

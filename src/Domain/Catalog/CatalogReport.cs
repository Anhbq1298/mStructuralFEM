using Structural.Core.Diagnostics;
using System.Collections.Immutable;
namespace Structural.Core.Domain;

public sealed record CatalogReport(ImmutableArray<MemberInfo> Members, ValidationResult Validation);

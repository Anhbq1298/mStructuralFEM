using Structural.Core.Diagnostics;
using System.Collections.Immutable;

namespace Structural.Application.Queries;

public sealed record GeometryIssue(string Problem, ImmutableArray<ObjectId> Objects);

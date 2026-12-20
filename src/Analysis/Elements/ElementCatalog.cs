using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Analysis.Elements;

/// <summary>Turns element records into elements by record type. A new kind of element is added here, without changing the solver.</summary>
public sealed class ElementCatalog
{
    private readonly ImmutableDictionary<Type, Func<IAnalyticalElement, Func<int, V3>, IElement>> factories;

    private ElementCatalog(ImmutableDictionary<Type, Func<IAnalyticalElement, Func<int, V3>, IElement>> factories) => this.factories = factories;

    public static ElementCatalog Default { get; } = From(ElementRegistry.Default);

    /// <summary>The frame, truss, triangle, quad and spring elements with the given formulations.</summary>
    public static ElementCatalog From(ElementRegistry formulations) => new ElementCatalog(ImmutableDictionary<Type, Func<IAnalyticalElement, Func<int, V3>, IElement>>.Empty)
        .With<Frame>((f, at) => f.Behavior == FrameBehavior.Truss ? new TrussElement(f, at(f.J) - at(f.I))
            : new FrameElement(f, at(f.J) - at(f.I), formulations.Frame))
        .With<WallTriangle>((p, at) => new TriangleElement(p, at(p.J) - at(p.I), at(p.K) - at(p.I), formulations.For(p)))
        .With<ShellQuad>((q, at) => new QuadElement(q, [at(q.I), at(q.J), at(q.K), at(q.L)], formulations.Quad))
        .With<JointSpring>((s, _) => new SpringElement(s));

    /// <summary>A copy that also makes elements from records of type T, or makes them in a new way.</summary>
    public ElementCatalog With<T>(Func<T, Func<int, V3>, IElement> factory) where T : IAnalyticalElement =>
        new(factories.SetItem(typeof(T), (record, at) => factory((T)record, at)));

    /// <param name="position">Global position of a node in m.</param>
    public IElement Create(IAnalyticalElement record, Func<int, V3> position) => factories.TryGetValue(record.GetType(), out var factory)
        ? factory(record, position) : throw new InvalidDataException($"MS1605 No element formulation for {record.GetType().Name} {record.Id}.");
}

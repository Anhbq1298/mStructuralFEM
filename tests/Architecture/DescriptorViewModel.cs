using Structural.Hosts.Desktop;

namespace Architecture;

/// <summary>Intentional violation for the compiled ViewModel boundary check.</summary>
internal sealed class DescriptorViewModel
{
    public event Action<IReadOnlyList<FormDescriptor>>? Requested;

    public void Open() => Requested?.Invoke([]);
}

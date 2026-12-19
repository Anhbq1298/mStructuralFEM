using System.Windows;

namespace Structural.Hosts.Desktop;

/// <summary>Opens forms from their descriptors. A modeless form opens once and then comes to the front.</summary>
internal sealed class DialogService(Window owner, FormContext context, Func<ResourceDictionary> theme)
{
    private readonly Dictionary<string, DialogShell> open = [];

    public DialogShell Create(FormDescriptor form) => new(form, form.ViewModel(context), theme()) { Owner = owner };

    public void Open(FormDescriptor form)
    {
        if (form.Modal)
        {
            Create(form).ShowDialog();
            return;
        }
        if (open.TryGetValue(form.Id, out var shown))
        {
            shown.Activate();
            return;
        }
        var window = Create(form);
        open.Add(form.Id, window);
        window.Closed += (_, _) => open.Remove(form.Id);
        window.Show();
    }
}

using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;

namespace Structural.Hosts.Desktop;

/// <summary>The window around every form: selection summary, form, messages and buttons.</summary>
internal sealed partial class DialogShell : Window
{
    public DialogShell(FormDescriptor form, DialogViewModelBase model, ResourceDictionary theme)
    {
        // The palette comes first, so the form finds its brushes.
        Resources.MergedDictionaries.Add(theme);
        Resources.MergedDictionaries.Add(new() { Source = new("pack://application:,,,/mStructural.Desktop;component/Controls/Fields.xaml") });
        InitializeComponent();
        Form = form;
        Title = form.Title;
        Width = form.Width;
        DataContext = model;
        AutomationProperties.SetAutomationId(this, "Form." + form.Id);
        if (form.Modal) ApplyKey.Visibility = Visibility.Collapsed;
        if (!model.HasDraft)
        {
            OkKey.Visibility = Visibility.Collapsed;
            ApplyKey.Visibility = Visibility.Collapsed;
            ResetKey.Visibility = Visibility.Collapsed;
            Note.Visibility = Visibility.Collapsed;
        }
        model.FormRequested += request =>
        {
            var next = DefinitionFamilies.Resolve(request);
            new DialogShell(next, next.ViewModel(model.Context), theme) { Owner = this }.ShowDialog();
        };
        Body.Content = form.View();
        model.CloseRequested += Close;
        Closed += (_, _) => model.Dispose();
        Loaded += (_, _) =>
        {
            if (!Body.MoveFocus(new(FocusNavigationDirection.First)) || !IsKeyboardFocusWithin)
                HelpKey.Focus();
        };
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key != Key.F1) return;
            HelpClick(this, e);
            e.Handled = true;
        };
    }

    public FormDescriptor Form { get; }

    private void HelpClick(object sender, RoutedEventArgs e) =>
        HelpPane.Visibility = HelpPane.IsVisible ? Visibility.Collapsed : Visibility.Visible;
}

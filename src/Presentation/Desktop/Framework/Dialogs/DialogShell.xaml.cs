using System.Windows;
using System.Windows.Data;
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
        bool assigns = model.GetType().GetProperty("Summary") != null;
        SummaryPane.Visibility = assigns ? Visibility.Visible : Visibility.Collapsed;
        if (assigns) SummaryText.SetBinding(TextBlock.TextProperty, new Binding("Summary") { Mode = BindingMode.OneWay });
        if (form.Modal) ApplyKey.Visibility = Visibility.Collapsed;
        if (!model.HasDraft)
        {
            OkKey.Visibility = Visibility.Collapsed;
            ApplyKey.Visibility = Visibility.Collapsed;
            ResetKey.Visibility = Visibility.Collapsed;
            Note.Visibility = Visibility.Collapsed;
        }
        model.FormRequested += next => new DialogShell(next, next.ViewModel(model.Context), theme) { Owner = this }.ShowDialog();
        Body.Content = form.View();
        if (model.HasDraft) Hide(Note);
        Hide(Outcome);
        model.CloseRequested += Close;
        Closed += (_, _) => model.Dispose();
        Loaded += (_, _) => Body.MoveFocus(new(FocusNavigationDirection.First));
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key != Key.F1) return;
            HelpClick(this, e);
            e.Handled = true;
        };
    }

    public FormDescriptor Form { get; }

    private static void Hide(FrameworkElement item)
    {
        var property = item is TextBox ? TextBox.TextProperty : TextBlock.TextProperty;
        void Show() => item.Visibility = string.IsNullOrEmpty((string?)item.GetValue(property)) ? Visibility.Collapsed : Visibility.Visible;
        System.ComponentModel.DependencyPropertyDescriptor.FromProperty(property, item.GetType()).AddValueChanged(item, (_, _) => Show());
        Show();
    }

    private void HelpClick(object sender, RoutedEventArgs e) =>
        HelpPane.Visibility = HelpPane.IsVisible ? Visibility.Collapsed : Visibility.Visible;
}

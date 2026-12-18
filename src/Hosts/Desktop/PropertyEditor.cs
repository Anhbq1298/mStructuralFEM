using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace Structural.Hosts.Desktop;

internal static class PropertyEditor
{
    public static Button Render(StackPanel panel, PropertiesViewModel form, Action submit, bool compact = false)
    {
        panel.Children.Clear();
        var heading = new TextBlock
        {
            Text = form.Title,
            FontWeight = FontWeights.SemiBold,
            FontSize = compact ? 14 : 18,
            Margin = new(0, 0, 0, 12)
        };
        panel.Children.Add(heading);
        foreach (var field in form.Fields)
        {
            if (field.Key == "IP")
            {
                panel.Children.Add(new TextBlock
                {
                    Text = "Enter Fixed, 0 for free, or a positive spring stiffness in the units shown.",
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new(0, 10, 0, 6)
                });
            }
            var row = new DockPanel { Margin = new(0, 3, 0, 3) };
            var label = new TextBlock
            {
                Text = field.Label,
                Width = compact ? 88 : 130,
                VerticalAlignment = VerticalAlignment.Center
            };
            row.Children.Add(label);
            Control input;
            if (field.Options is { } options)
            {
                var box = new ComboBox
                {
                    ItemsSource = options,
                    DisplayMemberPath = nameof(Option.Text),
                    SelectedItem = options.Single(o => Equals(o.Value, field.Initial)),
                    MinWidth = 90
                };
                box.SelectionChanged += (_, _) =>
                {
                    if (box.SelectedItem is Option option)
                    {
                        form.Set(field.Key, option.Value);
                    }
                };
                input = box;
            }
            else if (field.Initial is bool flag)
            {
                var check = new CheckBox { IsChecked = flag, VerticalAlignment = VerticalAlignment.Center };
                check.Checked += (_, _) => form.Set(field.Key, true);
                check.Unchecked += (_, _) => form.Set(field.Key, false);
                input = check;
            }
            else
            {
                var box = new TextBox { Text = field.Initial.ToString(), MinWidth = 75 };
                box.TextChanged += (_, _) => form.Set(field.Key, box.Text ?? string.Empty);
                input = box;
            }
            AutomationProperties.SetAutomationId(input, "Property." + field.Key);
            AutomationProperties.SetName(input, field.Label);
            row.Children.Add(input);
            panel.Children.Add(row);
        }
        var apply = new Button
        {
            Content = "Apply changes",
            Margin = new(0, 14, 0, 0),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            MinHeight = 32
        };
        AutomationProperties.SetAutomationId(apply, "Property.Apply");
        apply.Click += (_, _) => submit();
        panel.Children.Add(apply);
        return apply;
    }
}

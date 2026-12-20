using CommunityToolkit.Mvvm.Input;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Structural.Hosts.Desktop;

/// <summary>Adds menu items that share commands with buttons and keys. A command decides alone when it is enabled.</summary>
internal sealed class MenuBuilder(Window window, OperationViewModel operation)
{
    // The window handles these itself, because a text box needs them first.
    private static readonly string[] Shown = ["Delete", "Ctrl+Z", "Ctrl+Y"];

    /// <summary>Wraps a view action. A failure ends in the status line.</summary>
    public ICommand Command(Action action) => new RelayCommand(() =>
    {
        if (operation.IsIdle) operation.Try(action);
    });

    public MenuItem Add(ItemsControl parent, string title, ICommand command, string shortcut = "", object? icon = null)
    {
        var item = new MenuItem { Header = title, Command = command, InputGestureText = shortcut, Icon = icon };
        parent.Items.Add(item);
        if (shortcut.Length > 0 && !Shown.Contains(shortcut))
        {
            window.InputBindings.Add(new KeyBinding(command, (KeyGesture)new KeyGestureConverter().ConvertFromInvariantString(shortcut)!));
        }
        return item;
    }

    public MenuItem Add(ItemsControl parent, string title, Action action, string shortcut = "") => Add(parent, title, Command(action), shortcut);

    public static MenuItem Submenu(ItemsControl parent, string title)
    {
        var found = parent.Items.OfType<MenuItem>().FirstOrDefault(i => Equals(i.Header, title));
        if (found == null) parent.Items.Add(found = new MenuItem { Header = title });
        return found;
    }

    public void Toggle(ItemsControl parent, string title, bool initial, Action<bool> update)
    {
        var item = new MenuItem { Header = title, IsCheckable = true, IsChecked = initial };
        item.Click += (_, _) => operation.Try(() => update(item.IsChecked));
        parent.Items.Add(item);
    }

    /// <summary>One item of the group is checked at a time.</summary>
    public void Choice<T>(ItemsControl parent, string title, IEnumerable<(string Title, T Value)> values, T initial, Action<T> update, Func<T>? current = null)
    {
        var menu = Submenu(parent, title);
        foreach (var (text, value) in values)
        {
            var item = new MenuItem { Header = text, IsCheckable = true, IsChecked = Equals(value, initial) };
            if (current != null) menu.SubmenuOpened += (_, _) => item.IsChecked = Equals(current(), value);
            item.Click += (_, _) =>
            {
                update(value);
                foreach (var other in menu.Items.OfType<MenuItem>()) other.IsChecked = other == item;
            };
            menu.Items.Add(item);
        }
    }

    /// <summary>Shows what does not exist yet, without hiding it.</summary>
    public static void Pending(ItemsControl parent, params string[] titles)
    {
        foreach (string title in titles)
        {
            var item = new MenuItem { Header = title, IsEnabled = false, ToolTip = "This operation is unavailable in the native preview." };
            ToolTipService.SetShowOnDisabled(item, true);
            parent.Items.Add(item);
        }
    }
}

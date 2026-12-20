using System.Windows;

namespace Structural.Hosts.Desktop;

/// <summary>One form: where it sits in the menus and how to build it. A form without its capability has no descriptor.</summary>
internal sealed record FormDescriptor(string Id, string Title, string Menu, Func<FrameworkElement> View,
    Func<FormContext, DialogViewModelBase> ViewModel, bool Modal = false, double Width = 400, string Shortcut = "");

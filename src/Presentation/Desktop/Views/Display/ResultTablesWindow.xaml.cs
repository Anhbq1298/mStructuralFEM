using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace Structural.Hosts.Desktop;

/// <summary>Shows result tables beside the editor. The columns follow the chosen table.</summary>
internal sealed partial class ResultTablesWindow : Window
{
    private readonly ResultTablesViewModel tables;

    public ResultTablesWindow(Window owner, ResultTablesViewModel tables)
    {
        this.tables = tables;
        Resources.MergedDictionaries.Add(owner.Resources);
        DataContext = tables;
        InitializeComponent();
        Owner = owner;
        tables.PropertyChanged += Follow;
        ShowColumns();
        Loaded += (_, _) => SourceList.Focus();
        Closed += (_, _) =>
        {
            tables.PropertyChanged -= Follow;
            tables.Dispose();
        };
    }

    private void Follow(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ResultTablesViewModel.Headers)) ShowColumns();
    }

    private void ShowColumns()
    {
        Grid.Columns.Clear();
        for (int i = 0; i < tables.Headers.Count; i++)
        {
            Grid.Columns.Add(new DataGridTextColumn { Header = tables.Headers[i], Binding = new Binding($"[{i}]") { Mode = BindingMode.OneWay }, MinWidth = 72, Width = new(1, DataGridLengthUnitType.Star) });
        }
    }

    private void CloseClick(object sender, RoutedEventArgs e) => Close();
}

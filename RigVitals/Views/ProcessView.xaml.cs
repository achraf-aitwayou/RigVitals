using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using RigVitals.Models;
using RigVitals.ViewModels;

namespace RigVitals.Views;

public partial class ProcessView : UserControl
{
    public ProcessView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (DataContext is not ProcessViewModel vm)
            return;

        // Keep the grid sorted by CPU usage, busiest first.
        ICollectionView view = CollectionViewSource.GetDefaultView(vm.Rows);
        view.SortDescriptions.Clear();
        view.SortDescriptions.Add(new SortDescription(nameof(ProcessRow.CpuPercent), ListSortDirection.Descending));

        vm.Updated += OnRowsUpdated;
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (DataContext is ProcessViewModel vm)
            vm.Updated -= OnRowsUpdated;
    }

    private void OnRowsUpdated()
    {
        // In-place property changes do not re-sort automatically; refresh the view.
        ICollectionView view = CollectionViewSource.GetDefaultView(((ProcessViewModel)DataContext).Rows);
        view.Refresh();
    }
}
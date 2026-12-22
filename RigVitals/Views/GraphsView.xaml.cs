using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using RigVitals.ViewModels;

namespace RigVitals.Views;

public partial class GraphsView : UserControl
{
    private DispatcherTimer? _refreshTimer;

    public GraphsView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (DataContext is not GraphsViewModel vm)
            return;

        // Hand the ScottPlot plots over to the WpfPlot hosts. WpfPlotBase.Plot has an
        // internal setter, so Reset() is the supported way to swap a control's plot.
        CpuTempPlot.Reset(vm.CpuTemperature.Plot);
        GpuTempPlot.Reset(vm.GpuTemperature.Plot);
        CpuLoadPlot.Reset(vm.CpuLoad.Plot);
        NetworkPlot.Reset(vm.NetworkThroughput.Plot);

        // Throttled rendering (~4 Hz) keeps CPU usage low regardless of poll rate.
        _refreshTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _refreshTimer.Tick += OnRefreshTick;
        _refreshTimer.Start();
    }

    private void OnRefreshTick(object? sender, EventArgs e)
    {
        if (DataContext is not GraphsViewModel vm)
            return;

        CpuTempPlot.Refresh();
        GpuTempPlot.Refresh();
        CpuLoadPlot.Refresh();
        NetworkPlot.Refresh();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (_refreshTimer != null)
        {
            _refreshTimer.Stop();
            _refreshTimer.Tick -= OnRefreshTick;
            _refreshTimer = null;
        }
    }
}
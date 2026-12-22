using ScottPlot;

namespace RigVitals.Services;

/// <summary>
/// A live strip-chart series: ScottPlot 5 <see cref="DataLogger"/> plottable with a
/// sliding X axis. The view refreshes the plot on a throttled DispatcherTimer; data is
/// appended from the polling thread via <see cref="Add"/> (DataLogger is thread-safe
/// enough for our single-producer pattern — adds are lock-protected internally).
/// </summary>
public sealed class LiveSeries
{
    private readonly Plot _plot;
    private readonly ScottPlot.Plottables.DataLogger _logger;
    private long _x;

    public LiveSeries(string title, string yLabel, Color lineColor)
    {
        Title = title;
        _plot = new Plot();
        _logger = _plot.Add.DataLogger();
        _logger.AxisManager = new ScottPlot.AxisLimitManagers.Slide();
        _logger.LineColor = lineColor;
        _logger.LineWidth = 2;
        _plot.FigureBackground.Color = new Color(22, 22, 26);
        _plot.DataBackground.Color = new Color(30, 30, 36);
        _plot.Title(title);
        _plot.YLabel(yLabel);
        _plot.XLabel("samples");
    }

    public string Title { get; }

    /// <summary>The underlying ScottPlot plot to host in a WpfPlot control.</summary>
    public Plot Plot => _plot;

    /// <summary>
    /// Recolors the series in place — line color, figure/data backgrounds, and axis + title
    /// text. The hosting WpfPlot control repaints on its own refresh timer, so changes appear live.
    /// </summary>
    public void Recolor(Color line, Color figure, Color data, Color text)
    {
        _logger.LineColor = line;
        _plot.FigureBackground.Color = figure;
        _plot.DataBackground.Color = data;
        _plot.Axes.Color(text);
    }

    public void Add(double y)
    {
        _logger.Add((double)_x++, y);
    }
}
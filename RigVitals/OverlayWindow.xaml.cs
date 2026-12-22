using System.Windows;
using System.Windows.Interop;
using RigVitals.Models;
using RigVitals.Services;

namespace RigVitals;

/// <summary>
/// Borderless, click-through mini-HUD. WS_EX_TRANSPARENT makes all mouse input pass
/// through to the windows beneath; toggle it with Ctrl+Shift+O or the tray menu.
/// </summary>
public partial class OverlayWindow : Window
{
    public OverlayWindow()
    {
        InitializeComponent();
        SourceInitialized += OnSourceInitialized;
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        IntPtr hwnd = new WindowInteropHelper(this).Handle;
        int exStyle = NativeMethods.GetWindowLongEx(hwnd, NativeMethods.GWL_EXSTYLE);
        NativeMethods.SetWindowLongPtr(
            hwnd,
            NativeMethods.GWL_EXSTYLE,
            new IntPtr(exStyle | NativeMethods.WS_EX_TRANSPARENT | NativeMethods.WS_EX_TOOLWINDOW));
    }

    /// <summary>Positions the auto-height window in the given screen corner.</summary>
    public void PositionInCorner(OverlayCorner corner, double margin = 16)
    {
        Rect workArea = SystemParameters.WorkArea;
        double width = ActualWidth > 0 ? ActualWidth : Width;
        double height = ActualHeight > 0 ? ActualHeight : Height;

        (double left, double top) = corner switch
        {
            OverlayCorner.TopLeft => (workArea.Left + margin, workArea.Top + margin),
            OverlayCorner.TopRight => (workArea.Right - width - margin, workArea.Top + margin),
            OverlayCorner.BottomLeft => (workArea.Left + margin, workArea.Bottom - height - margin),
            OverlayCorner.BottomRight => (workArea.Right - width - margin, workArea.Bottom - height - margin),
            _ => (workArea.Right - width - margin, workArea.Top + margin),
        };

        Left = left;
        Top = top;
    }
}
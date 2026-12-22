using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using RigVitals.Services;

namespace RigVitals;

/// <summary>
/// Application shell. Closing the window hides it to the tray (exit is tray-menu only);
/// hosts the global Ctrl+Shift+O hotkey and forwards tray callback messages.
/// </summary>
public partial class MainWindow : Window
{
    private const int OverlayHotkeyId = 0x4242;
    private const int StealthHotkeyId = 0x4243;
    private const int CyclePresetHotkeyId = 0x4244;

    private HwndSource? _source;
    private bool _allowClose;

    /// <summary>Raised when the global overlay hotkey (Ctrl+Shift+O) is pressed.</summary>
    public event Action? OverlayHotkeyPressed;

    /// <summary>Raised when the stealth toggle hotkey (Ctrl+Shift+B) is pressed.</summary>
    public event Action? StealthHotkeyPressed;

    /// <summary>Raised when the preset-cycle hotkey (Ctrl+Shift+C) is pressed.</summary>
    public event Action? CyclePresetHotkeyPressed;

    /// <summary>Raised with the raw tray callback message (lParam) on tray events.</summary>
    public event Action<uint>? TrayMessageReceived;

    public MainWindow()
    {
        InitializeComponent();
        SourceInitialized += OnSourceInitialized;
        Closing += OnClosing;
    }

    /// <summary>The Win32 handle of this window (valid after SourceInitialized).</summary>
    public IntPtr WindowHandle => new WindowInteropHelper(this).Handle;

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        _source = HwndSource.FromHwnd(WindowHandle);
        _source?.AddHook(WndProc);

        // Ctrl+Shift+O toggles the click-through overlay.
        uint vk = (uint)KeyInterop.VirtualKeyFromKey(Key.O);
        NativeMethods.RegisterHotKey(WindowHandle, OverlayHotkeyId, NativeMethods.MOD_CONTROL | NativeMethods.MOD_SHIFT, vk);

        // Ctrl+Shift+B toggles 0% opacity (floating text) mode; Ctrl+Shift+C cycles styling presets.
        NativeMethods.RegisterHotKey(WindowHandle, StealthHotkeyId, NativeMethods.MOD_CONTROL | NativeMethods.MOD_SHIFT,
            (uint)KeyInterop.VirtualKeyFromKey(Key.B));
        NativeMethods.RegisterHotKey(WindowHandle, CyclePresetHotkeyId, NativeMethods.MOD_CONTROL | NativeMethods.MOD_SHIFT,
            (uint)KeyInterop.VirtualKeyFromKey(Key.C));
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        switch (msg)
        {
            case NativeMethods.WM_HOTKEY when wParam.ToInt32() == OverlayHotkeyId:
                OverlayHotkeyPressed?.Invoke();
                handled = true;
                break;

            case NativeMethods.WM_HOTKEY when wParam.ToInt32() == StealthHotkeyId:
                StealthHotkeyPressed?.Invoke();
                handled = true;
                break;

            case NativeMethods.WM_HOTKEY when wParam.ToInt32() == CyclePresetHotkeyId:
                CyclePresetHotkeyPressed?.Invoke();
                handled = true;
                break;

            case int m when m == unchecked((int)NativeMethods.WM_TRAYICON):
                TrayMessageReceived?.Invoke((uint)lParam.ToInt64());
                handled = true;
                break;
        }
        return IntPtr.Zero;
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (!_allowClose)
        {
            // Hide to tray instead of exiting; exit is tray-menu only.
            e.Cancel = true;
            Hide();
        }
    }

    /// <summary>Allows the window to actually close (used on tray Exit).</summary>
    public void RequestExit()
    {
        _allowClose = true;
        Close();
    }

    protected override void OnClosed(EventArgs e)
    {
        NativeMethods.UnregisterHotKey(WindowHandle, OverlayHotkeyId);
        NativeMethods.UnregisterHotKey(WindowHandle, StealthHotkeyId);
        NativeMethods.UnregisterHotKey(WindowHandle, CyclePresetHotkeyId);
        _source?.RemoveHook(WndProc);
        base.OnClosed(e);
    }
}
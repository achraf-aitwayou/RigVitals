using System.Drawing;
using System.Runtime.InteropServices;

namespace RigVitals.Services;

/// <summary>
/// System tray (notification area) icon with tooltip and right-click menu.
/// All native interop is read-only window management — no registry, no hardware access.
/// </summary>
public sealed class TrayIconService : IDisposable
{
    private const uint WM_LBUTTONDBLCLK = 0x0203;
    private const uint WM_RBUTTONUP = 0x0205;
    private const uint ID_SHOW = 1;
    private const uint ID_OVERLAY = 2;
    private const uint ID_EXIT = 3;
    private const int MaxTooltipChars = 100; // Windows truncates tray tooltips anyway.

    private NativeMethods.NOTIFYICONDATA _nid;
    private bool _installed;

    /// <summary>True once <see cref="Install"/> has successfully added the tray icon.</summary>
    public bool IsInstalled => _installed;
    private Icon? _icon;

    /// <summary>User asked to restore the main window (double-click or menu).</summary>
    public event Action? ShowRequested;

    /// <summary>User asked to toggle the click-through overlay.</summary>
    public event Action? ToggleOverlayRequested;

    /// <summary>User asked to quit the application.</summary>
    public event Action? ExitRequested;

    public void Install(IntPtr ownerWindow)
    {
        if (_installed || ownerWindow == IntPtr.Zero)
            return;

        _icon = new Icon(SystemIcons.Application, SystemIcons.Application.Size);
        _nid = new NativeMethods.NOTIFYICONDATA
        {
            cbSize = (uint)Marshal.SizeOf<NativeMethods.NOTIFYICONDATA>(),
            hWnd = ownerWindow,
            uID = 1,
            uFlags = NativeMethods.NIF_MESSAGE | NativeMethods.NIF_ICON | NativeMethods.NIF_TIP,
            uCallbackMessage = NativeMethods.WM_TRAYICON,
            hIcon = _icon.Handle,
            szTip = "RigVitals — read-only hardware monitor",
        };

        _installed = NativeMethods.Shell_NotifyIcon(NativeMethods.NIM_ADD, ref _nid);
    }

    public void UpdateTooltip(string text)
    {
        if (!_installed)
            return;
        if (text.Length > MaxTooltipChars)
            text = text[..MaxTooltipChars];
        _nid.szTip = text;
        NativeMethods.Shell_NotifyIcon(NativeMethods.NIM_MODIFY, ref _nid);
    }

    /// <summary>
    /// Feed the raw lParam of the tray callback message here. Called from the owner
    /// window's HwndSource hook when <see cref="NativeMethods.WM_TRAYICON"/> arrives.
    /// </summary>
    public void HandleTrayMessage(uint message)
    {
        switch (message)
        {
            case WM_LBUTTONDBLCLK:
                ShowRequested?.Invoke();
                break;
            case WM_RBUTTONUP:
                ShowContextMenu();
                break;
        }
    }

    private void ShowContextMenu()
    {
        IntPtr menu = NativeMethods.CreatePopupMenu();
        if (menu == IntPtr.Zero)
            return;
        try
        {
            NativeMethods.AppendMenu(menu, NativeMethods.MF_STRING, ID_SHOW, "Show RigVitals");
            NativeMethods.AppendMenu(menu, NativeMethods.MF_STRING, ID_OVERLAY, "Toggle overlay (Ctrl+Shift+O)");
            NativeMethods.AppendMenu(menu, NativeMethods.MF_SEPARATOR, 0, null);
            NativeMethods.AppendMenu(menu, NativeMethods.MF_STRING, ID_EXIT, "Exit");

            if (!NativeMethods.GetCursorPos(out NativeMethods.POINT cursor))
                cursor = default;

            uint command = NativeMethods.TrackPopupMenu(
                menu,
                NativeMethods.TPM_RIGHTBUTTON | NativeMethods.TPM_RETURNCMD,
                cursor.X,
                cursor.Y,
                0,
                IntPtr.Zero,
                IntPtr.Zero);

            switch (command)
            {
                case ID_SHOW:
                    ShowRequested?.Invoke();
                    break;
                case ID_OVERLAY:
                    ToggleOverlayRequested?.Invoke();
                    break;
                case ID_EXIT:
                    ExitRequested?.Invoke();
                    break;
            }
        }
        finally
        {
            NativeMethods.DestroyMenu(menu);
        }
    }

    public void Remove()
    {
        if (!_installed)
            return;
        _nid.uFlags = 0;
        NativeMethods.Shell_NotifyIcon(NativeMethods.NIM_DELETE, ref _nid);
        _installed = false;
    }

    public void Dispose()
    {
        Remove();
        _icon?.Dispose();
        _icon = null;
    }
}
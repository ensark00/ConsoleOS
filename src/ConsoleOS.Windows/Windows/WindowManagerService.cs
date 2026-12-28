using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using ConsoleOS.Core.Interfaces;
using ConsoleOS.Core.Models;

namespace ConsoleOS.Windows.Windowing;

public sealed class WindowManagerService : IWindowManagerService
{
    public IReadOnlyList<RunningWindowInfo> GetRunningWindows(nint excludeHandle)
    {
        var results = new List<RunningWindowInfo>();
        var shellWindow = GetShellWindow();

        EnumWindows((hWnd, _) =>
        {
            if (hWnd == excludeHandle || hWnd == shellWindow)
                return true;

            if (!IsWindowVisible(hWnd))
                return true;

            // Skip cloaked UWP/background windows
            if (DwmGetWindowAttribute(hWnd, 14 /* DWMWA_CLOAKED */, out int cloaked, sizeof(int)) == 0 && cloaked != 0)
                return true;

            int exStyle = GetWindowLong(hWnd, -20 /* GWL_EXSTYLE */);
            if ((exStyle & 0x00000080 /* WS_EX_TOOLWINDOW */) != 0)
                return true;

            int len = GetWindowTextLength(hWnd);
            if (len <= 0) return true;

            var sb = new StringBuilder(len + 1);
            GetWindowText(hWnd, sb, sb.Capacity);
            var title = sb.ToString().Trim();
            if (string.IsNullOrWhiteSpace(title)) return true;

            GetWindowThreadProcessId(hWnd, out uint pid);
            if (pid == 0 || pid == Environment.ProcessId)
                return true;

            string procName = string.Empty;
            string? exePath = null;
            try
            {
                using var proc = Process.GetProcessById((int)pid);
                procName = proc.ProcessName;
                try { exePath = proc.MainModule?.FileName; } catch { }
            }
            catch { }

            if (procName.Equals("TextInputHost", StringComparison.OrdinalIgnoreCase) ||
                procName.Equals("ApplicationFrameHost", StringComparison.OrdinalIgnoreCase) && title.Equals("Program Manager", StringComparison.OrdinalIgnoreCase))
                return true;

            bool responding = SendMessageTimeout(hWnd, 0, nint.Zero, nint.Zero, 0x0002 /* SMTO_ABORTIFHUNG */, 60, out _) != nint.Zero;
            var screen = System.Windows.Forms.Screen.FromHandle(hWnd);

            results.Add(new RunningWindowInfo
            {
                Handle = hWnd,
                ProcessId = (int)pid,
                ProcessName = procName,
                Title = title,
                ExecutablePath = exePath,
                IsMinimized = IsIconic(hWnd),
                IsMaximized = IsZoomed(hWnd),
                IsResponding = responding,
                MonitorDeviceName = screen.DeviceName
            });

            return true;
        }, nint.Zero);

        return results;
    }

    public bool SwitchToWindow(nint handle)
    {
        if (handle == nint.Zero || !IsWindow(handle)) return false;
        if (IsIconic(handle))
            ShowWindow(handle, 9 /* SW_RESTORE */);

        uint fgThread = GetWindowThreadProcessId(GetForegroundWindow(), out _);
        uint curThread = GetCurrentThreadId();
        if (fgThread != curThread)
            AttachThreadInput(curThread, fgThread, true);

        bool ok = SetForegroundWindow(handle);
        BringWindowToTop(handle);

        if (fgThread != curThread)
            AttachThreadInput(curThread, fgThread, false);

        return ok;
    }

    public bool MinimizeWindow(nint handle) => IsWindow(handle) && ShowWindow(handle, 6 /* SW_MINIMIZE */);

    public bool MaximizeOrRestoreWindow(nint handle)
    {
        if (!IsWindow(handle)) return false;
        return ShowWindow(handle, IsZoomed(handle) ? 9 /* SW_RESTORE */ : 3 /* SW_MAXIMIZE */);
    }

    public bool CloseWindow(nint handle)
    {
        if (!IsWindow(handle)) return false;
        return PostMessage(handle, 0x0010 /* WM_CLOSE */, nint.Zero, nint.Zero);
    }

    public bool MoveWindowToMonitor(nint handle, DisplayMonitorInfo monitor)
    {
        if (!IsWindow(handle)) return false;
        bool wasMax = IsZoomed(handle);
        if (wasMax) ShowWindow(handle, 9);

        if (!GetWindowRect(handle, out var rect)) return false;
        int width = Math.Min(monitor.WorkWidth, rect.Right - rect.Left);
        int height = Math.Min(monitor.WorkHeight, rect.Bottom - rect.Top);
        int x = monitor.WorkX + (monitor.WorkWidth - width) / 2;
        int y = monitor.WorkY + (monitor.WorkHeight - height) / 2;

        bool ok = SetWindowPos(handle, nint.Zero, x, y, width, height, 0x0014 /* SWP_NOACTIVATE | SWP_NOZORDER */);
        if (wasMax) ShowWindow(handle, 3);
        return ok;
    }

    public nint GetForegroundWindowHandle() => GetForegroundWindow();

    public bool IsGameOrExternalFullscreenForeground(nint selfHandle)
    {
        var fg = GetForegroundWindow();
        if (fg == nint.Zero || fg == selfHandle)
            return false;

        GetWindowThreadProcessId(fg, out uint pid);
        if (pid == Environment.ProcessId)
            return false;

        if (!GetWindowRect(fg, out var rect))
            return false;

        var screen = System.Windows.Forms.Screen.FromHandle(fg);
        var bounds = screen.Bounds;
        bool coversScreen = (rect.Right - rect.Left) >= bounds.Width - 4 &&
                            (rect.Bottom - rect.Top) >= bounds.Height - 4;
        return coversScreen;
    }

    private delegate bool EnumWindowsProc(nint hWnd, nint lParam);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, nint lParam);

    [DllImport("user32.dll")]
    private static extern nint GetShellWindow();

    [DllImport("user32.dll")]
    private static extern bool IsWindow(nint hWnd);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(nint hWnd);

    [DllImport("user32.dll")]
    private static extern bool IsIconic(nint hWnd);

    [DllImport("user32.dll")]
    private static extern bool IsZoomed(nint hWnd);

    [DllImport("user32.dll")]
    private static extern int GetWindowLong(nint hWnd, int nIndex);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowTextLength(nint hWnd);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(nint hWnd, StringBuilder lpString, int nMaxCount);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll")]
    private static extern nint GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(nint hWnd);

    [DllImport("user32.dll")]
    private static extern bool BringWindowToTop(nint hWnd);

    [DllImport("user32.dll")]
    private static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(nint hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    private static extern bool PostMessage(nint hWnd, uint msg, nint wParam, nint lParam);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(nint hWnd, nint hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(nint hWnd, out RECT lpRect);

    [DllImport("user32.dll")]
    private static extern nint SendMessageTimeout(nint hWnd, uint msg, nint wParam, nint lParam, uint fuFlags, uint uTimeout, out nint lpdwResult);

    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(nint hwnd, int dwAttribute, out int pvAttribute, int cbAttribute);

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int Left, Top, Right, Bottom; }
}


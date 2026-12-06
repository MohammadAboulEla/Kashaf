using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Kashaf.Models;

namespace Kashaf.Services;

public static class ForegroundAppService
{
    private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
    private const uint GA_ROOT = 2;

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetCursorPos(out POINT lpPoint);

    [DllImport("user32.dll")]
    private static extern IntPtr WindowFromPoint(POINT point);

    [DllImport("user32.dll")]
    private static extern IntPtr GetAncestor(IntPtr hwnd, uint gaFlags);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(uint dwDesiredAccess, [MarshalAs(UnmanagedType.Bool)] bool bInheritHandle, uint dwProcessId);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool QueryFullProcessImageName(IntPtr hProcess, int dwFlags, StringBuilder lpExeName, ref int lpdwSize);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(IntPtr hObject);

    public static string? GetForegroundExeName()
    {
        return GetExeNameForWindow(GetForegroundWindow(), ignoreSelf: false);
    }

    public static string? GetCursorWindowExeName()
    {
        if (!GetCursorPos(out var pt))
            return null;

        var hwnd = WindowFromPoint(pt);
        if (hwnd == IntPtr.Zero)
            return null;

        var root = GetAncestor(hwnd, GA_ROOT);
        if (root != IntPtr.Zero)
            hwnd = root;

        return GetExeNameForWindow(hwnd, ignoreSelf: true);
    }

    private static string? GetExeNameForWindow(IntPtr hwnd, bool ignoreSelf)
    {
        if (hwnd == IntPtr.Zero)
            return null;

        GetWindowThreadProcessId(hwnd, out var pid);
        if (pid == 0 || (ignoreSelf && pid == (uint)Environment.ProcessId))
            return null;

        var handle = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        if (handle == IntPtr.Zero)
            return null;

        try
        {
            var sb = new StringBuilder(1024);
            var size = sb.Capacity;
            return QueryFullProcessImageName(handle, 0, sb, ref size)
                ? Path.GetFileName(sb.ToString())
                : null;
        }
        finally
        {
            CloseHandle(handle);
        }
    }

    public static bool IsForegroundAppAllowed(TargetScopeMode mode, IReadOnlyCollection<string> scopedApps)
    {
        if (mode == TargetScopeMode.AllApps)
            return true;

        var fgExe = GetForegroundExeName();
        var cursorExe = GetCursorWindowExeName();

        if (mode == TargetScopeMode.OnlyListed)
        {
            // Fail closed when the foreground process cannot be resolved, or when hovering over a different unlisted window.
            if (string.IsNullOrEmpty(fgExe) || !IsInList(fgExe, scopedApps))
                return false;

            if (!string.IsNullOrEmpty(cursorExe) && !IsInList(cursorExe, scopedApps))
                return false;

            return true;
        }

        // AllExcept: block if either the focused window or the hovered window is in the exclusion list.
        if (!string.IsNullOrEmpty(fgExe) && IsInList(fgExe, scopedApps))
            return false;

        if (!string.IsNullOrEmpty(cursorExe) && IsInList(cursorExe, scopedApps))
            return false;

        return true;
    }

    private static bool IsInList(string exeName, IReadOnlyCollection<string> scopedApps)
    {
        return scopedApps.Any(a => string.Equals(a, exeName, StringComparison.OrdinalIgnoreCase));
    }
}

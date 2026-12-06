using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Ocri.Models;

namespace Ocri.Services;

public static class ForegroundAppService
{
    private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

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
        var hwnd = GetForegroundWindow();
        if (hwnd == IntPtr.Zero)
            return null;

        GetWindowThreadProcessId(hwnd, out var pid);
        if (pid == 0)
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

        var exeName = GetForegroundExeName();

        if (mode == TargetScopeMode.OnlyListed)
        {
            // Fail closed when the foreground process cannot be resolved.
            return !string.IsNullOrEmpty(exeName)
                && scopedApps.Any(a => string.Equals(a, exeName, StringComparison.OrdinalIgnoreCase));
        }

        // AllExcept: allow when process is unknown or not in the exclusion list.
        return string.IsNullOrEmpty(exeName)
            || !scopedApps.Any(a => string.Equals(a, exeName, StringComparison.OrdinalIgnoreCase));
    }
}

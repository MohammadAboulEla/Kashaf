using System.Runtime.InteropServices;

namespace Kashaf.Services;

public static class CursorVisibilityService
{
    private const uint CURSOR_SHOWING = 0x00000001;

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct CURSORINFO
    {
        public int cbSize;
        public uint flags;
        public IntPtr hCursor;
        public POINT ptScreenPos;
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetCursorInfo(ref CURSORINFO pci);

    /// <summary>
    /// Returns true only when the system cursor is shown and has a non-null handle.
    /// Fails open if GetCursorInfo fails.
    /// </summary>
    public static bool IsCursorVisible()
    {
        var ci = new CURSORINFO { cbSize = Marshal.SizeOf<CURSORINFO>() };
        if (!GetCursorInfo(ref ci))
            return true;

        return (ci.flags & CURSOR_SHOWING) != 0 && ci.hCursor != IntPtr.Zero;
    }
}

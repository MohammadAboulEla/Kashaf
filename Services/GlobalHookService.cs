using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using Ocri.Models;
using Drawing = System.Drawing;

namespace Ocri.Services;

public sealed class GlobalHookService : IDisposable
{
    private const int WH_KEYBOARD_LL = 13;
    private const int WM_KEYDOWN = 0x0100;
    private const int WM_KEYUP = 0x0101;
    private const int WM_SYSKEYDOWN = 0x0104;
    private const int WM_SYSKEYUP = 0x0105;

    private const int VK_LSHIFT = 0xA0;
    private const int VK_RSHIFT = 0xA1;
    private const int VK_LCONTROL = 0xA2;
    private const int VK_LMENU = 0xA4;
    private const int VK_RMENU = 0xA5;

    private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct KBDLLHOOKSTRUCT
    {
        public uint vkCode;
        public uint scanCode;
        public uint flags;
        public uint time;
        public UIntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr GetModuleHandle(string? lpModuleName);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetCursorPos(out POINT lpPoint);

    private readonly Dispatcher _dispatcher;
    private readonly LowLevelKeyboardProc _proc;
    private IntPtr _hookId;
    private bool _isDown;
    private bool _cancelled;
    private int _activeVkCode;
    private Drawing.Point _startPoint;

    public bool IsEnabled { get; set; } = true;
    public TriggerKeyOption TriggerKey { get; set; } = TriggerKeyOption.AnyShift;

    public event Action<Drawing.Point>? CaptureStarted;
    public event Action<Drawing.Point, Drawing.Point>? CaptureCompleted;
    public event Action? CaptureCancelled;

    public GlobalHookService(Dispatcher dispatcher)
    {
        _dispatcher = dispatcher;
        _proc = HookCallback;
    }

    public void Start()
    {
        if (_hookId != IntPtr.Zero)
            return;

        using var curProcess = Process.GetCurrentProcess();
        using var curModule = curProcess.MainModule;
        var moduleHandle = GetModuleHandle(curModule?.ModuleName);
        _hookId = SetWindowsHookEx(WH_KEYBOARD_LL, _proc, moduleHandle, 0);

        if (_hookId == IntPtr.Zero)
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Failed to install global keyboard hook.");
    }

    public static Drawing.Point GetPhysicalCursorPos()
    {
        return GetCursorPos(out var pt) ? new Drawing.Point(pt.X, pt.Y) : Drawing.Point.Empty;
    }

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && IsEnabled)
        {
            var msg = wParam.ToInt32();
            var info = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(lParam);
            var vk = (int)info.vkCode;
            var isKeyDown = msg == WM_KEYDOWN || msg == WM_SYSKEYDOWN;
            var isKeyUp = msg == WM_KEYUP || msg == WM_SYSKEYUP;

            if (isKeyDown)
            {
                if (!_isDown && IsConfiguredTriggerKey(vk))
                {
                    _isDown = true;
                    _cancelled = false;
                    _activeVkCode = vk;
                    _startPoint = GetPhysicalCursorPos();
                    _dispatcher.BeginInvoke(() => CaptureStarted?.Invoke(_startPoint));
                }
                else if (_isDown && vk != _activeVkCode)
                {
                    // Any other key pressed while holding trigger (e.g. Shift+A or Esc) cancels capture.
                    if (!_cancelled)
                    {
                        _cancelled = true;
                        _dispatcher.BeginInvoke(() => CaptureCancelled?.Invoke());
                    }
                }
            }
            else if (isKeyUp && _isDown && vk == _activeVkCode)
            {
                _isDown = false;
                var wasCancelled = _cancelled;
                _cancelled = false;
                _activeVkCode = 0;

                if (!wasCancelled)
                {
                    var endPoint = GetPhysicalCursorPos();
                    var startPoint = _startPoint;
                    _dispatcher.BeginInvoke(() => CaptureCompleted?.Invoke(startPoint, endPoint));
                }
            }
        }

        return CallNextHookEx(_hookId, nCode, wParam, lParam);
    }

    private bool IsConfiguredTriggerKey(int vk) => TriggerKey switch
    {
        TriggerKeyOption.AnyShift => vk == VK_LSHIFT || vk == VK_RSHIFT,
        TriggerKeyOption.LeftShift => vk == VK_LSHIFT,
        TriggerKeyOption.RightShift => vk == VK_RSHIFT,
        TriggerKeyOption.LeftAlt => vk == VK_LMENU,
        TriggerKeyOption.RightAlt => vk == VK_RMENU,
        TriggerKeyOption.LeftCtrl => vk == VK_LCONTROL,
        _ => false
    };

    public void Dispose()
    {
        if (_hookId != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_hookId);
            _hookId = IntPtr.Zero;
        }
        GC.SuppressFinalize(this);
    }
}

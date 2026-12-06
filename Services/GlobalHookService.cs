using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using Kashaf.Models;
using Drawing = System.Drawing;

namespace Kashaf.Services;

public sealed class GlobalHookService : IDisposable
{
    private const int WH_KEYBOARD_LL = 13;
    private const int WM_KEYDOWN = 0x0100;
    private const int WM_KEYUP = 0x0101;
    private const int WM_SYSKEYDOWN = 0x0104;
    private const int WM_SYSKEYUP = 0x0105;
    private const int VK_ESCAPE = 0x1B;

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

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int vKey);

    private readonly Dispatcher _dispatcher;
    private readonly LowLevelKeyboardProc _proc;
    private readonly HashSet<int> _triggerKeys = [TriggerKeyHelper.VK_SHIFT];
    private readonly HashSet<int> _pressedKeys = [];
    private readonly List<int> _staleKeysBuffer = [];
    private IntPtr _hookId;
    private bool _isCapturing;
    private bool _cancelled;
    private Drawing.Point _startPoint;

    public bool IsEnabled { get; set; } = true;
    public bool IsSuspended { get; set; }
    public Func<bool>? CanStartCapture { get; set; }
    public Func<bool>? CanCompleteCapture { get; set; }

    public event Action<Drawing.Point>? CaptureStarted;
    public event Action<Drawing.Point, Drawing.Point>? CaptureCompleted;
    public event Action? CaptureCancelled;
    public event Action? EscapePressed;

    public GlobalHookService(Dispatcher dispatcher)
    {
        _dispatcher = dispatcher;
        _proc = HookCallback;
    }

    public void SetTriggerKeys(IEnumerable<int> vkCodes)
    {
        _triggerKeys.Clear();
        foreach (var vk in vkCodes)
            _triggerKeys.Add(TriggerKeyHelper.NormalizeVk(vk));

        if (_triggerKeys.Count == 0)
            _triggerKeys.Add(TriggerKeyHelper.VK_SHIFT);

        _pressedKeys.Clear();
        _isCapturing = false;
        _cancelled = false;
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
        if (nCode >= 0 && IsEnabled && !IsSuspended)
        {
            var msg = wParam.ToInt32();
            var info = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(lParam);
            var vk = TriggerKeyHelper.NormalizeVk((int)info.vkCode);
            var isKeyDown = msg == WM_KEYDOWN || msg == WM_SYSKEYDOWN;
            var isKeyUp = msg == WM_KEYUP || msg == WM_SYSKEYUP;

            if (isKeyDown)
            {
                _pressedKeys.Add(vk);

                if (!_isCapturing)
                {
                    if (vk == VK_ESCAPE)
                        _dispatcher.BeginInvoke(() => EscapePressed?.Invoke());

                    // Prune any stale keys whose key-up was missed (e.g. UAC or focus switch) without allocating.
                    _staleKeysBuffer.Clear();
                    foreach (var k in _pressedKeys)
                    {
                        if (k != vk && !IsKeyPhysicallyDown(k))
                            _staleKeysBuffer.Add(k);
                    }
                    foreach (var stale in _staleKeysBuffer)
                        _pressedKeys.Remove(stale);

                    if (_triggerKeys.Count > 0 && _pressedKeys.SetEquals(_triggerKeys))
                    {
                        if (CanStartCapture is null || CanStartCapture())
                        {
                            _isCapturing = true;
                            _cancelled = false;
                            var startPoint = GetPhysicalCursorPos();
                            _startPoint = startPoint;
                            _dispatcher.BeginInvoke(() => CaptureStarted?.Invoke(startPoint));
                        }
                    }
                }
                else if ((vk == VK_ESCAPE || !_triggerKeys.Contains(vk)) && !_cancelled)
                {
                    _cancelled = true;
                    _dispatcher.BeginInvoke(() => CaptureCancelled?.Invoke());
                }
            }
            else if (isKeyUp)
            {
                _pressedKeys.Remove(vk);

                if (_isCapturing && _triggerKeys.Contains(vk))
                {
                    _isCapturing = false;
                    var wasCancelled = _cancelled;
                    _cancelled = false;

                    if (!wasCancelled && (CanCompleteCapture is null || CanCompleteCapture()))
                    {
                        var endPoint = GetPhysicalCursorPos();
                        var startPoint = _startPoint;
                        _dispatcher.BeginInvoke(() => CaptureCompleted?.Invoke(startPoint, endPoint));
                    }
                }
            }
        }

        return CallNextHookEx(_hookId, nCode, wParam, lParam);
    }

    public bool AreTriggerKeysPhysicallyDown()
    {
        if (_triggerKeys.Count == 0)
            return false;

        foreach (var vk in _triggerKeys)
        {
            if (!IsKeyPhysicallyDown(vk))
                return false;
        }
        return true;
    }

    public void CancelActiveCapture(bool keysReleased)
    {
        if (!_isCapturing)
            return;

        if (keysReleased)
        {
            _isCapturing = false;
            _cancelled = false;
            _pressedKeys.Clear();
        }
        else
        {
            // Keep _isCapturing true until key-up so key-repeat does not re-trigger.
            _cancelled = true;
        }
    }

    private static bool IsKeyPhysicallyDown(int normalizedVk)
    {
        if (normalizedVk == TriggerKeyHelper.VK_LWIN)
        {
            return (GetAsyncKeyState(TriggerKeyHelper.VK_LWIN) & 0x8000) != 0
                || (GetAsyncKeyState(TriggerKeyHelper.VK_RWIN) & 0x8000) != 0;
        }

        return (GetAsyncKeyState(normalizedVk) & 0x8000) != 0;
    }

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

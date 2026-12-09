using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Threading;

namespace DeskCat.Input;

public enum CatMouseButton
{
    Left,
    Right,
    Middle
}

public sealed class InputHook : IDisposable
{
    private const long MouseMoveThrottleMs = 16; // ~60 Hz mouse updates for 60 fps animation

    private readonly Dispatcher _dispatcher;
    private readonly NativeMethods.LowLevelProc _keyboardProc;
    private readonly NativeMethods.LowLevelProc _mouseProc;
    private readonly HashSet<int> _heldKeys = new();
    private readonly object _keysLock = new();

    private IntPtr _keyboardHookId = IntPtr.Zero;
    private IntPtr _mouseHookId = IntPtr.Zero;
    private long _lastMouseMoveTick;
    private bool _disposed;

    public bool PrivacyMode { get; set; }

    public event Action<int, bool>? KeyStateChanged;
    public event Action<PawSide, bool>? PrivacyKeyActivity;
    public event Action<CatMouseButton, bool>? MouseButtonChanged;
    public event Action<int>? MouseWheelScrolled;
    public event Action<int, int>? MouseMoved;

    public InputHook(Dispatcher dispatcher)
    {
        _dispatcher = dispatcher;
        _keyboardProc = KeyboardHookCallback;
        _mouseProc = MouseHookCallback;
    }

    public void Start()
    {
        using var curProcess = Process.GetCurrentProcess();
        using var curModule = curProcess.MainModule;
        IntPtr moduleHandle = NativeMethods.GetModuleHandle(curModule?.ModuleName);

        if (_keyboardHookId == IntPtr.Zero)
        {
            _keyboardHookId = NativeMethods.SetWindowsHookEx(
                NativeMethods.WH_KEYBOARD_LL,
                _keyboardProc,
                moduleHandle,
                0);
        }

        if (_mouseHookId == IntPtr.Zero)
        {
            _mouseHookId = NativeMethods.SetWindowsHookEx(
                NativeMethods.WH_MOUSE_LL,
                _mouseProc,
                moduleHandle,
                0);
        }
    }

    private IntPtr KeyboardHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            int msg = wParam.ToInt32();
            bool isDown = msg == NativeMethods.WM_KEYDOWN || msg == NativeMethods.WM_SYSKEYDOWN;
            bool isUp = msg == NativeMethods.WM_KEYUP || msg == NativeMethods.WM_SYSKEYUP;

            if (isDown || isUp)
            {
                var hookStruct = Marshal.PtrToStructure<NativeMethods.KBDLLHOOKSTRUCT>(lParam);
                int vk = (int)hookStruct.vkCode;

                bool changed;
                lock (_keysLock)
                {
                    changed = isDown ? _heldKeys.Add(vk) : _heldKeys.Remove(vk);
                }

                if (changed)
                {
                    DispatchKeyEvent(vk, isDown);
                }
            }
        }

        return NativeMethods.CallNextHookEx(_keyboardHookId, nCode, wParam, lParam);
    }

    private IntPtr MouseHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            int msg = wParam.ToInt32();
            switch (msg)
            {
                case NativeMethods.WM_MOUSEMOVE:
                {
                    long now = Environment.TickCount64;
                    if (now - _lastMouseMoveTick >= MouseMoveThrottleMs)
                    {
                        _lastMouseMoveTick = now;
                        var pt = Marshal.PtrToStructure<NativeMethods.MSLLHOOKSTRUCT>(lParam).pt;
                        _dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
                            MouseMoved?.Invoke(pt.X, pt.Y));
                    }
                    break;
                }
                case NativeMethods.WM_LBUTTONDOWN:
                    _dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
                        MouseButtonChanged?.Invoke(CatMouseButton.Left, true));
                    break;
                case NativeMethods.WM_LBUTTONUP:
                    _dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
                        MouseButtonChanged?.Invoke(CatMouseButton.Left, false));
                    break;
                case NativeMethods.WM_RBUTTONDOWN:
                    _dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
                        MouseButtonChanged?.Invoke(CatMouseButton.Right, true));
                    break;
                case NativeMethods.WM_RBUTTONUP:
                    _dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
                        MouseButtonChanged?.Invoke(CatMouseButton.Right, false));
                    break;
                case NativeMethods.WM_MBUTTONDOWN:
                    _dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
                        MouseButtonChanged?.Invoke(CatMouseButton.Middle, true));
                    break;
                case NativeMethods.WM_MBUTTONUP:
                    _dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
                        MouseButtonChanged?.Invoke(CatMouseButton.Middle, false));
                    break;
                case NativeMethods.WM_MOUSEWHEEL:
                {
                    var hs = Marshal.PtrToStructure<NativeMethods.MSLLHOOKSTRUCT>(lParam);
                    short delta = (short)((hs.mouseData >> 16) & 0xFFFF);
                    int dir = delta >= 0 ? 1 : -1;
                    _dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
                        MouseWheelScrolled?.Invoke(dir));
                    break;
                }
            }
        }

        return NativeMethods.CallNextHookEx(_mouseHookId, nCode, wParam, lParam);
    }

    internal void DispatchKeyEvent(int vkCode, bool isDown)
    {
        if (PrivacyMode)
        {
            PawSide side = KeyboardLayout.GetPawForVk(vkCode);
            _dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
            {
                PrivacyKeyActivity?.Invoke(side, isDown);
            });
            return;
        }

        _dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
        {
            KeyStateChanged?.Invoke(vkCode, isDown);
        });
    }

    public static bool IsForegroundFullscreen(IntPtr selfHwnd)
    {
        IntPtr fg = NativeMethods.GetForegroundWindow();
        if (fg == IntPtr.Zero || fg == selfHwnd)
        {
            return false;
        }

        var className = new StringBuilder(256);
        if (NativeMethods.GetClassName(fg, className, className.Capacity) > 0)
        {
            string cls = className.ToString();
            if (cls == "Progman" || cls == "WorkerW")
            {
                return false;
            }
        }

        if (!NativeMethods.GetWindowRect(fg, out var rect))
        {
            return false;
        }

        IntPtr monitor = NativeMethods.MonitorFromWindow(fg, NativeMethods.MONITOR_DEFAULTTONEAREST);
        if (monitor == IntPtr.Zero)
        {
            return false;
        }

        var mi = new NativeMethods.MONITORINFO
        {
            cbSize = Marshal.SizeOf<NativeMethods.MONITORINFO>()
        };
        if (!NativeMethods.GetMonitorInfo(monitor, ref mi))
        {
            return false;
        }

        return rect.Left <= mi.rcMonitor.Left &&
               rect.Top <= mi.rcMonitor.Top &&
               rect.Right >= mi.rcMonitor.Right &&
               rect.Bottom >= mi.rcMonitor.Bottom;
    }

    public void ClearHeldKeys()
    {
        lock (_keysLock)
        {
            _heldKeys.Clear();
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        if (_keyboardHookId != IntPtr.Zero)
        {
            NativeMethods.UnhookWindowsHookEx(_keyboardHookId);
            _keyboardHookId = IntPtr.Zero;
        }

        if (_mouseHookId != IntPtr.Zero)
        {
            NativeMethods.UnhookWindowsHookEx(_mouseHookId);
            _mouseHookId = IntPtr.Zero;
        }

        ClearHeldKeys();
    }
}

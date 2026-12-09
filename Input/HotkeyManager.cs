using System;
using System.Collections.Generic;
using System.Windows.Input;
using System.Windows.Interop;

namespace DeskCat.Input;

public sealed class HotkeyManager : IDisposable
{
    private const int LockHotkeyId = 1;
    private const int PrivacyHotkeyId = 2;

    private readonly IntPtr _hwnd;
    private readonly HwndSource? _source;
    private bool _lockRegistered;
    private bool _privacyRegistered;
    private bool _disposed;

    public event Action? LockPressed;
    public event Action? PrivacyPressed;

    public HotkeyManager(IntPtr hwnd)
    {
        _hwnd = hwnd;
        _source = HwndSource.FromHwnd(hwnd);
        _source?.AddHook(WndProc);
    }

    public void Register(string lockHotkey, string privacyHotkey)
    {
        if (_disposed || _hwnd == IntPtr.Zero) return;

        UnregisterAll();

        if (TryParse(lockHotkey, out uint lockMod, out uint lockVk))
        {
            _lockRegistered = NativeMethods.RegisterHotKey(
                _hwnd,
                LockHotkeyId,
                lockMod | NativeMethods.MOD_NOREPEAT,
                lockVk);
        }

        if (TryParse(privacyHotkey, out uint privacyMod, out uint privacyVk))
        {
            _privacyRegistered = NativeMethods.RegisterHotKey(
                _hwnd,
                PrivacyHotkeyId,
                privacyMod | NativeMethods.MOD_NOREPEAT,
                privacyVk);
        }
    }

    private void UnregisterAll()
    {
        if (_hwnd == IntPtr.Zero) return;

        if (_lockRegistered)
        {
            NativeMethods.UnregisterHotKey(_hwnd, LockHotkeyId);
            _lockRegistered = false;
        }

        if (_privacyRegistered)
        {
            NativeMethods.UnregisterHotKey(_hwnd, PrivacyHotkeyId);
            _privacyRegistered = false;
        }
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == NativeMethods.WM_HOTKEY)
        {
            int id = wParam.ToInt32();
            if (id == LockHotkeyId)
            {
                LockPressed?.Invoke();
                handled = true;
            }
            else if (id == PrivacyHotkeyId)
            {
                PrivacyPressed?.Invoke();
                handled = true;
            }
        }

        return IntPtr.Zero;
    }

    private static readonly Dictionary<string, uint> NamedKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        ["SPACE"] = 0x20,
        ["ENTER"] = 0x0D,
        ["RETURN"] = 0x0D,
        ["TAB"] = 0x09,
        ["ESC"] = 0x1B,
        ["ESCAPE"] = 0x1B,
        ["BACK"] = 0x08,
        ["BACKSPACE"] = 0x08,
        ["DELETE"] = 0x2E,
        ["DEL"] = 0x2E,
        ["INSERT"] = 0x2D,
        ["INS"] = 0x2D,
        ["HOME"] = 0x24,
        ["END"] = 0x23,
        ["PAGEUP"] = 0x21,
        ["PGUP"] = 0x21,
        ["PAGEDOWN"] = 0x22,
        ["PGDN"] = 0x22,
        ["UP"] = 0x26,
        ["DOWN"] = 0x28,
        ["LEFT"] = 0x25,
        ["RIGHT"] = 0x27,
        ["PAUSE"] = 0x13,
        ["CAPSLOCK"] = 0x14,
        ["PRINTSCREEN"] = 0x2C
    };

    public static bool TryParse(string hotkey, out uint modifiers, out uint vk)
    {
        modifiers = 0;
        vk = 0;

        if (string.IsNullOrWhiteSpace(hotkey))
        {
            return false;
        }

        string[] parts = hotkey.Split('+');
        string? keyToken = null;

        foreach (string rawPart in parts)
        {
            string part = rawPart.Trim();
            if (string.IsNullOrEmpty(part))
            {
                return false;
            }

            if (part.Equals("Ctrl", StringComparison.OrdinalIgnoreCase) ||
                part.Equals("Control", StringComparison.OrdinalIgnoreCase))
            {
                modifiers |= NativeMethods.MOD_CONTROL;
            }
            else if (part.Equals("Alt", StringComparison.OrdinalIgnoreCase))
            {
                modifiers |= NativeMethods.MOD_ALT;
            }
            else if (part.Equals("Shift", StringComparison.OrdinalIgnoreCase))
            {
                modifiers |= NativeMethods.MOD_SHIFT;
            }
            else if (part.Equals("Win", StringComparison.OrdinalIgnoreCase) ||
                     part.Equals("Windows", StringComparison.OrdinalIgnoreCase))
            {
                modifiers |= NativeMethods.MOD_WIN;
            }
            else
            {
                if (keyToken is not null)
                {
                    return false;
                }
                keyToken = part;
            }
        }

        if (keyToken is null)
        {
            return false;
        }

        if (keyToken.Length == 1)
        {
            char c = char.ToUpperInvariant(keyToken[0]);
            if ((c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9'))
            {
                vk = c;
                return true;
            }
        }

        if (keyToken.Length >= 2 &&
            (keyToken[0] == 'F' || keyToken[0] == 'f') &&
            int.TryParse(keyToken.Substring(1), out int fNum) &&
            fNum >= 1 && fNum <= 24)
        {
            vk = (uint)(0x70 + fNum - 1);
            return true;
        }

        if (NamedKeys.TryGetValue(keyToken, out uint namedVk))
        {
            vk = namedVk;
            return true;
        }

        if (Enum.TryParse<Key>(keyToken, ignoreCase: true, out Key wpfKey) && wpfKey != Key.None)
        {
            int virtualKey = KeyInterop.VirtualKeyFromKey(wpfKey);
            if (virtualKey > 0)
            {
                vk = (uint)virtualKey;
                return true;
            }
        }

        return false;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        UnregisterAll();
        _source?.RemoveHook(WndProc);
    }
}

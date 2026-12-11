using System.Runtime.InteropServices;

namespace RateTray.Dictation;

internal sealed class KeyboardHoldHook : IDisposable
{
    private const int WhKeyboardLl = 13;
    private const int WmKeyDown = 0x100, WmKeyUp = 0x101, WmSysKeyDown = 0x104, WmSysKeyUp = 0x105;
    private readonly HookProc _callback;
    private readonly SynchronizationContext _ui;
    private readonly Action<bool> _onHold;
    private IntPtr _hook;
    private bool _held;
    private readonly string _shortcut;

    private delegate IntPtr HookProc(int code, IntPtr wparam, IntPtr lparam);
    [DllImport("user32.dll", SetLastError = true)] private static extern IntPtr SetWindowsHookEx(int id, HookProc callback, IntPtr module, uint thread);
    [DllImport("user32.dll")] private static extern bool UnhookWindowsHookEx(IntPtr hook);
    [DllImport("user32.dll")] private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr wparam, IntPtr lparam);
    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);

    public KeyboardHoldHook(string shortcut, SynchronizationContext ui, Action<bool> onHold)
    {
        _shortcut = shortcut;
        _ui = ui;
        _onHold = onHold;
        _callback = Handle;
        _hook = SetWindowsHookEx(WhKeyboardLl, _callback, IntPtr.Zero, 0);
        if (_hook == IntPtr.Zero) throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
    }

    private IntPtr Handle(int code, IntPtr wparam, IntPtr lparam)
    {
        if (code >= 0 && ((int)wparam == WmKeyDown || (int)wparam == WmKeyUp ||
                          (int)wparam == WmSysKeyDown || (int)wparam == WmSysKeyUp))
        {
            var key = Marshal.ReadInt32(lparam);
            var down = (int)wparam is WmKeyDown or WmSysKeyDown;
            bool Pressed(int value) => (GetAsyncKeyState(value) & 0x8000) != 0;
            var ctrl = Pressed(0x11) || (key == 0xA2 && down) || (key == 0xA3 && down);
            var other = _shortcut == "Ctrl+Alt" ? Pressed(0x12) || ((key is 0xA4 or 0xA5) && down)
                : Pressed(0x5B) || Pressed(0x5C) || ((key is 0x5B or 0x5C) && down);
            if (!down && (key is 0x11 or 0xA2 or 0xA3 or 0x12 or 0xA4 or 0xA5 or 0x5B or 0x5C))
            {
                if (key is 0x11 or 0xA2 or 0xA3) ctrl = false;
                else other = false;
            }
            var held = ctrl && other;
            if (held != _held)
            {
                _held = held;
                _ui.Post(_ => _onHold(held), null);
            }
        }
        return CallNextHookEx(_hook, code, wparam, lparam);
    }

    public void Dispose()
    {
        if (_hook == IntPtr.Zero) return;
        UnhookWindowsHookEx(_hook);
        _hook = IntPtr.Zero;
    }
}

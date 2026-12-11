using System.Runtime.InteropServices;

namespace RateTray.Dictation;

internal static class CursorPaste
{
    [StructLayout(LayoutKind.Sequential)] private struct KeyInput
    {
        public ushort VirtualKey, Scan;
        public uint Flags, Time;
        public IntPtr ExtraInfo;
    }
    [StructLayout(LayoutKind.Sequential)] private struct MouseInput
    {
        public int Dx, Dy;
        public uint MouseData, Flags, Time;
        public IntPtr ExtraInfo;
    }
    [StructLayout(LayoutKind.Explicit)] private struct InputUnion
    {
        [FieldOffset(0)] public KeyInput Keyboard;
        [FieldOffset(0)] public MouseInput Mouse;
    }
    [StructLayout(LayoutKind.Sequential)] private struct Input
    {
        public uint Type;
        public InputUnion Data;
    }
    [DllImport("user32.dll", SetLastError = true)] private static extern uint SendInput(uint count, Input[] inputs, int size);

    public static async Task PasteAsync(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        IDataObject? previous = null;
        var changed = false;
        try
        {
            previous = await RetryClipboardAsync(() => Clipboard.GetDataObject());
            changed = true;
            await RetryClipboardAsync(() => { Clipboard.SetText(text); return true; });
            var keys = new[]
            {
                Key(0x11, false), Key(0x56, false), Key(0x56, true), Key(0x11, true),
            };
            if (SendInput((uint)keys.Length, keys, Marshal.SizeOf<Input>()) != keys.Length)
                throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
            await Task.Delay(500);
        }
        finally
        {
            if (changed && previous is not null)
            {
                await RetryClipboardAsync(() =>
                {
                    if (Clipboard.ContainsText() && Clipboard.GetText() == text)
                        Clipboard.SetDataObject(previous, true);
                    return true;
                });
            }
        }
    }

    private static async Task<T> RetryClipboardAsync<T>(Func<T> operation)
    {
        for (var attempt = 0; ; attempt++)
        {
            try { return operation(); }
            catch (ExternalException) when (attempt < 2) { await Task.Delay(75); }
        }
    }

    private static Input Key(ushort key, bool release) => new()
    {
        Type = 1,
        Data = new InputUnion { Keyboard = new KeyInput { VirtualKey = key, Flags = release ? 2u : 0u } },
    };
}

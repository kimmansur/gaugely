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
    [StructLayout(LayoutKind.Explicit)] private struct InputUnion
    {
        [FieldOffset(0)] public KeyInput Keyboard;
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
        var previous = Clipboard.GetDataObject();
        Clipboard.SetText(text);
        try
        {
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
            if (previous is not null && Clipboard.ContainsText() && Clipboard.GetText() == text)
                Clipboard.SetDataObject(previous, true);
        }
    }

    private static Input Key(ushort key, bool release) => new()
    {
        Type = 1,
        Data = new InputUnion { Keyboard = new KeyInput { VirtualKey = key, Flags = release ? 2u : 0u } },
    };
}

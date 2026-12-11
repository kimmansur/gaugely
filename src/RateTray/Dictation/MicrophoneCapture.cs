using System.Runtime.InteropServices;

namespace RateTray.Dictation;

internal sealed class MicrophoneCapture : IDisposable
{
    private const int BufferBytes = 3200;
    private const int BufferCount = 4;
    private const int WimData = 0x3C0;
    private const int CallbackFunction = 0x30000;
    private readonly WaveCallback _callback;
    private readonly List<(IntPtr Header, IntPtr Data)> _buffers = [];
    private readonly MemoryStream _audio = new();
    private IntPtr _device;
    private readonly object _gate = new();
    private readonly object _lifecycle = new();
    private bool _recording;
    private bool _disposed;

    [StructLayout(LayoutKind.Sequential)]
    private struct WaveFormat
    {
        public ushort FormatTag, Channels;
        public uint SamplesPerSecond, BytesPerSecond;
        public ushort BlockAlign, BitsPerSample, ExtraSize;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WaveHeader
    {
        public IntPtr Data;
        public uint BufferLength, BytesRecorded;
        public IntPtr User;
        public uint Flags, Loops;
        public IntPtr Next, Reserved;
    }

    private delegate void WaveCallback(IntPtr device, uint message, IntPtr instance, IntPtr param1, IntPtr param2);
    [DllImport("winmm.dll")] private static extern int waveInOpen(out IntPtr handle, uint deviceId, ref WaveFormat format, WaveCallback callback, IntPtr instance, uint flags);
    [DllImport("winmm.dll")] private static extern int waveInPrepareHeader(IntPtr handle, IntPtr header, uint size);
    [DllImport("winmm.dll")] private static extern int waveInUnprepareHeader(IntPtr handle, IntPtr header, uint size);
    [DllImport("winmm.dll")] private static extern int waveInAddBuffer(IntPtr handle, IntPtr header, uint size);
    [DllImport("winmm.dll")] private static extern int waveInStart(IntPtr handle);
    [DllImport("winmm.dll")] private static extern int waveInReset(IntPtr handle);
    [DllImport("winmm.dll")] private static extern int waveInClose(IntPtr handle);

    public MicrophoneCapture()
    {
        _callback = OnWave;
        var format = new WaveFormat { FormatTag = 1, Channels = 1, SamplesPerSecond = 16000,
            BytesPerSecond = 32000, BlockAlign = 2, BitsPerSample = 16 };
        var result = waveInOpen(out _device, uint.MaxValue, ref format, _callback, IntPtr.Zero, CallbackFunction);
        if (result != 0) throw new InvalidOperationException($"waveInOpen: {result}");
        try
        {
            var size = (uint)Marshal.SizeOf<WaveHeader>();
            for (var i = 0; i < BufferCount; i++)
            {
                var data = Marshal.AllocHGlobal(BufferBytes);
                var header = Marshal.AllocHGlobal((int)size);
                _buffers.Add((header, data));
                Marshal.StructureToPtr(new WaveHeader { Data = data, BufferLength = BufferBytes }, header, false);
                Check(waveInPrepareHeader(_device, header, size));
                Check(waveInAddBuffer(_device, header, size));
            }
            lock (_gate) _recording = true;
            Check(waveInStart(_device));
        }
        catch { Dispose(); throw; }
    }

    private static void Check(int code)
    {
        if (code != 0) throw new InvalidOperationException($"waveIn: {code}");
    }

    private void OnWave(IntPtr device, uint message, IntPtr instance, IntPtr param1, IntPtr param2)
    {
        if (message != WimData) return;
        try
        {
            lock (_gate)
            {
                if (!_recording || _disposed) return;
                var header = Marshal.PtrToStructure<WaveHeader>(param1);
                if (header.BytesRecorded > 0)
                {
                    var bytes = new byte[header.BytesRecorded];
                    Marshal.Copy(header.Data, bytes, 0, bytes.Length);
                    _audio.Write(bytes);
                }
                if (waveInAddBuffer(device, param1, (uint)Marshal.SizeOf<WaveHeader>()) != 0)
                    _recording = false;
            }
        }
        catch
        {
            // Never allow an exception to escape into winmm's unmanaged callback thread.
            lock (_gate) _recording = false;
        }
    }

    public float[] Stop()
    {
        lock (_lifecycle)
        {
            lock (_gate) _recording = false;
            if (_device != IntPtr.Zero) Check(waveInReset(_device));
            byte[] bytes;
            lock (_gate) bytes = _audio.ToArray();
            var samples = new float[bytes.Length / 2];
            for (var i = 0; i < samples.Length; i++) samples[i] = BitConverter.ToInt16(bytes, i * 2) / 32768f;
            return samples;
        }
    }

    public void Dispose()
    {
        lock (_lifecycle)
        {
            lock (_gate)
            {
                if (_disposed) return;
                _recording = false;
                _disposed = true;
            }
            if (_device != IntPtr.Zero)
            {
                waveInReset(_device);
                var size = (uint)Marshal.SizeOf<WaveHeader>();
                foreach (var (header, _) in _buffers)
                    waveInUnprepareHeader(_device, header, size);
                // If close fails, retain native buffers and managed state rather than free
                // memory that a still-running native callback may access.
                if (waveInClose(_device) != 0) return;
                _device = IntPtr.Zero;
                foreach (var (header, data) in _buffers)
                {
                    Marshal.FreeHGlobal(header);
                    Marshal.FreeHGlobal(data);
                }
                _buffers.Clear();
            }
            lock (_gate) _audio.Dispose();
        }
    }
}

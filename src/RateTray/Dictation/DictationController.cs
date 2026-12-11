using RateTray.Configuration;
using Whisper.net;

namespace RateTray.Dictation;

internal sealed class DictationController : IDisposable
{
    private readonly AppConfig _config;
    private readonly Action<DictationPhase> _status;
    private readonly Action<string> _error;
    private readonly DictationState _state = new();
    private readonly object _factoryGate = new();
    private KeyboardHoldHook? _hook;
    private MicrophoneCapture? _microphone;
    private WhisperFactory? _factory;
    private string? _factoryModel;
    private bool _processing;
    private bool _evictFactory;
    private bool _disposed;
    private int _generation;

    public DictationController(AppConfig config, Action<DictationPhase> status, Action<string> error)
    {
        _config = config;
        _status = status;
        _error = error;
    }

    public void Apply()
    {
        _hook?.Dispose();
        _hook = null;
        _microphone?.Dispose();
        _microphone = null;
        _state.Reset();
        _status(DictationPhase.Idle);
        Interlocked.Increment(ref _generation);
        lock (_factoryGate)
        {
            if (_factoryModel != _config.Dictation.Model || !_config.Dictation.Enabled)
            {
                if (_processing) _evictFactory = true;
                else ClearFactory();
            }
        }
        if (!_config.Dictation.Enabled || _disposed) return;
        var ui = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
        _hook = new KeyboardHoldHook(_config.Dictation.Shortcut, ui, OnHold);
    }

    private async void OnHold(bool pressed)
    {
        if (_disposed || !_config.Dictation.Enabled) return;
        if (pressed)
        {
            lock (_factoryGate) { if (_processing) return; }
            if (!_state.Begin()) return;
            var model = WhisperModels.All.First(m => m.Id == _config.Dictation.Model);
            if (!File.Exists(WhisperModels.PathFor(model)))
            {
                _state.Reset();
                _error("dictation.noModel");
                return;
            }
            try { _microphone = new MicrophoneCapture(); _status(DictationPhase.Recording); }
            catch (Exception ex) { _state.Reset(); _error(ex.Message); }
            return;
        }
        if (!_state.Stop()) return;
        float[] samples;
        try { samples = _microphone!.Stop(); }
        catch (Exception ex) { _state.Reset(); _error(ex.Message); return; }
        finally { _microphone?.Dispose(); _microphone = null; }
        _status(DictationPhase.Transcribing);
        var modelId = _config.Dictation.Model;
        var language = _config.Dictation.Language;
        var generation = Volatile.Read(ref _generation);
        lock (_factoryGate) _processing = true;
        try
        {
            var text = await Task.Run(async () =>
            {
                WhisperFactory factory;
                lock (_factoryGate)
                {
                    if (_factory is null || _factoryModel != modelId)
                    {
                        ClearFactory();
                        var model = WhisperModels.All.First(m => m.Id == modelId);
                        _factory = WhisperFactory.FromPath(WhisperModels.PathFor(model));
                        _factoryModel = modelId;
                    }
                    factory = _factory;
                }
                using var processor = factory.CreateBuilder().WithLanguage(language).Build();
                var parts = new List<string>();
                await foreach (var result in processor.ProcessAsync(samples)) parts.Add(result.Text);
                return string.Join(" ", parts).Trim();
            });
            if (!_disposed && _config.Dictation.Enabled && generation == Volatile.Read(ref _generation))
                await CursorPaste.PasteAsync(text);
        }
        catch (Exception ex) { if (!_disposed) _error(ex.Message); }
        finally
        {
            lock (_factoryGate)
            {
                _processing = false;
                if (_evictFactory) { ClearFactory(); _evictFactory = false; }
            }
            if (!_disposed && generation == Volatile.Read(ref _generation))
            {
                _state.Reset();
                _status(DictationPhase.Idle);
            }
        }
    }

    // Caller holds _factoryGate.
    private void ClearFactory()
    {
        _factory?.Dispose();
        _factory = null;
        _factoryModel = null;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Interlocked.Increment(ref _generation);
        _hook?.Dispose();
        _hook = null;
        _microphone?.Dispose();
        _microphone = null;
        _state.Reset();
        lock (_factoryGate)
        {
            if (_processing) _evictFactory = true;
            else ClearFactory();
        }
    }
}

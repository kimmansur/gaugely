using RateTray.Configuration;
using Whisper.net;

namespace RateTray.Dictation;

internal sealed class DictationController : IDisposable
{
    private readonly AppConfig _config;
    private readonly Action<DictationPhase> _status;
    private readonly Action<string> _error;
    private readonly DictationState _state = new();
    private KeyboardHoldHook? _hook;
    private MicrophoneCapture? _microphone;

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
        if (!_config.Dictation.Enabled) return;
        _hook = new KeyboardHoldHook(_config.Dictation.Shortcut,
            SynchronizationContext.Current ?? throw new InvalidOperationException("UI context missing"), OnHold);
    }

    private async void OnHold(bool pressed)
    {
        if (pressed)
        {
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
        try
        {
            var model = WhisperModels.All.First(m => m.Id == _config.Dictation.Model);
            var language = _config.Dictation.Language;
            var text = await Task.Run(async () =>
            {
                using var factory = WhisperFactory.FromPath(WhisperModels.PathFor(model));
                using var processor = factory.CreateBuilder().WithLanguage(language).Build();
                var parts = new List<string>();
                await foreach (var result in processor.ProcessAsync(samples)) parts.Add(result.Text);
                return string.Join(" ", parts).Trim();
            });
            await CursorPaste.PasteAsync(text);
        }
        catch (Exception ex) { _error(ex.Message); }
        finally { _state.Reset(); _status(DictationPhase.Idle); }
    }

    public void Dispose()
    {
        _hook?.Dispose();
        _microphone?.Dispose();
    }
}

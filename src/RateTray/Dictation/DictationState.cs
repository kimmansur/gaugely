namespace RateTray.Dictation;

internal enum DictationPhase { Idle, Recording, Transcribing }

internal sealed class DictationState
{
    public DictationPhase Phase { get; private set; }
    public bool Begin() { if (Phase != DictationPhase.Idle) return false; Phase = DictationPhase.Recording; return true; }
    public bool Stop() { if (Phase != DictationPhase.Recording) return false; Phase = DictationPhase.Transcribing; return true; }
    public void Reset() => Phase = DictationPhase.Idle;
}

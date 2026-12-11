namespace RateTray.Dictation;

internal sealed record WhisperModel(string Id, string Name, string FileName, long Bytes, string Sha256, bool Recommended)
{
    public Uri Url => new($"https://huggingface.co/ggerganov/whisper.cpp/resolve/main/{FileName}");
}

internal static class WhisperModels
{
    public static IReadOnlyList<WhisperModel> All { get; } =
    [
        new("small", "Whisper Small", "ggml-small.bin", 487601967, "1be3a9b2063867b937e64e2ec7483364a79917e157fa98c5d94b5c1fffea987b", true),
        new("medium", "Whisper Medium Q5", "ggml-medium-q5_0.bin", 539212467, "19fea4b380c3a618ec4723c3eef2eb785ffba0d0538cf43f8f235e7b3b34220f", false),
        new("turbo", "Whisper Turbo", "ggml-large-v3-turbo.bin", 1624555275, "1fc70f774d38eb169993ac391eea357ef47c88757ef72ee5943879b7e8e2bc69", false),
        new("large", "Whisper Large v3", "ggml-large-v3.bin", 3095033483, "64d182b440b98d5203c4f9bd541544d84c605196c4f7b845dfa11fb23594d1e2", false),
    ];

    public static string Directory => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Gaugely", "models");
    public static string PathFor(WhisperModel model) => Path.Combine(Directory, model.FileName);
}

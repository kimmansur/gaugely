using System.Security.Cryptography;
using System.Text;
using RateTray.Configuration;
using RateTray.Dictation;

namespace RateTray.Tests;

public class DictationTests
{
    [Fact]
    public void Catalog_has_official_urls_fixed_hashes_and_small_recommendation()
    {
        Assert.Equal(4, WhisperModels.All.Count);
        Assert.Single(WhisperModels.All, m => m.Recommended && m.Id == "small");
        foreach (var model in WhisperModels.All)
        {
            Assert.Matches("^[0-9a-f]{64}$", model.Sha256);
            Assert.Equal("huggingface.co", model.Url.Host);
            Assert.Equal("ggml-", model.FileName[..5]);
            Assert.True(model.Bytes > 0);
        }
    }

    [Fact]
    public void Config_is_off_by_default_and_repairs_unknown_choices()
    {
        Assert.False(new AppConfig().Dictation.Enabled);
        var config = ConfigStore.FromJson("""{"dictation":{"enabled":true,"model":"other","language":"xx","shortcut":"Win+Q"}}""");
        Assert.True(config.Dictation.Enabled);
        Assert.Equal("small", config.Dictation.Model);
        Assert.Equal("pt", config.Dictation.Language);
        Assert.Equal("Ctrl+Win", config.Dictation.Shortcut);
    }

    [Fact]
    public void State_does_not_overlap_recordings_or_transcriptions()
    {
        var state = new DictationState();
        Assert.True(state.Begin());
        Assert.False(state.Begin());
        Assert.True(state.Stop());
        Assert.False(state.Stop());
        Assert.False(state.Begin());
        state.Reset();
        Assert.True(state.Begin());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Download_promotes_only_exact_verified_stream(bool valid)
    {
        var bytes = Encoding.UTF8.GetBytes("fake whisper model");
        var hash = Convert.ToHexStringLower(SHA256.HashData(bytes));
        var model = new WhisperModel("fake", "Fake", "ggml-fake.bin", bytes.Length, valid ? hash : new string('0', 64), false);
        var directory = Path.Combine(Path.GetTempPath(), "gaugely-test-" + Guid.NewGuid());
        try
        {
            using var source = new MemoryStream(bytes);
            if (valid) await ModelDownloader.SaveVerifiedAsync(source, model, directory, null, CancellationToken.None);
            else await Assert.ThrowsAsync<InvalidDataException>(() => ModelDownloader.SaveVerifiedAsync(source, model, directory, null, CancellationToken.None));
            Assert.Equal(valid, File.Exists(Path.Combine(directory, model.FileName)));
            Assert.False(File.Exists(Path.Combine(directory, model.FileName + ".part")));
        }
        finally { if (Directory.Exists(directory)) Directory.Delete(directory, true); }
    }
}

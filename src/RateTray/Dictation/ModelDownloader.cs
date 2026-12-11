using System.Security.Cryptography;

namespace RateTray.Dictation;

internal static class ModelDownloader
{
    public static async Task SaveVerifiedAsync(Stream source, WhisperModel model, string directory,
        IProgress<double>? progress, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(directory);
        var target = Path.Combine(directory, model.FileName);
        var partial = target + ".part";
        try
        {
            await using var output = new FileStream(partial, FileMode.Create, FileAccess.Write, FileShare.None, 131072, true);
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            var buffer = new byte[131072];
            long total = 0;
            while (true)
            {
                var count = await source.ReadAsync(buffer, cancellationToken);
                if (count == 0) break;
                total += count;
                if (total > model.Bytes) throw new InvalidDataException("Model exceeds its expected size.");
                hash.AppendData(buffer, 0, count);
                await output.WriteAsync(buffer.AsMemory(0, count), cancellationToken);
                progress?.Report((double)total / model.Bytes);
            }
            await output.FlushAsync(cancellationToken);
            if (total != model.Bytes || !Convert.ToHexStringLower(hash.GetHashAndReset()).Equals(model.Sha256, StringComparison.Ordinal))
                throw new InvalidDataException("Model SHA-256 mismatch.");
            output.Close();
            File.Move(partial, target, true);
        }
        catch
        {
            File.Delete(partial);
            throw;
        }
    }

    public static async Task DownloadAsync(WhisperModel model, IProgress<double>? progress, CancellationToken token)
    {
        using var client = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
        using var response = await client.GetAsync(model.Url, HttpCompletionOption.ResponseHeadersRead, token);
        response.EnsureSuccessStatusCode();
        await using var source = await response.Content.ReadAsStreamAsync(token);
        await SaveVerifiedAsync(source, model, WhisperModels.Directory, progress, token);
    }
}

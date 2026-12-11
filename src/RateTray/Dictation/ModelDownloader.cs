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

    private sealed class StallTimeoutStream(Stream inner, TimeSpan timeout) : Stream
    {
        public override bool CanRead => inner.CanRead;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            using var stall = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            stall.CancelAfter(timeout);
            try { return await inner.ReadAsync(buffer, stall.Token); }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            { throw new TimeoutException("Model download stalled."); }
        }
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override void Flush() => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    public static async Task DownloadAsync(WhisperModel model, IProgress<double>? progress, CancellationToken token)
    {
        using var client = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
        using var response = await client.GetAsync(model.Url, HttpCompletionOption.ResponseHeadersRead, token);
        response.EnsureSuccessStatusCode();
        await using var source = await response.Content.ReadAsStreamAsync(token);
        using var stalled = new StallTimeoutStream(source, TimeSpan.FromSeconds(60));
        await SaveVerifiedAsync(stalled, model, WhisperModels.Directory, progress, token);
    }
}

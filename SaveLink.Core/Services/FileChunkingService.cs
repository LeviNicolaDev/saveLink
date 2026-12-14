using System.Buffers;
using System.Security.Cryptography;

namespace SaveLink.Core.Services;

public sealed class FileChunkingService : IChunkingService
{
    public async Task<FileChunkingResult> ChunkFileAsync(
        string filePath,
        int chunkSize = IChunkingService.DefaultChunkSize,
        CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);

        if (chunkSize is < IChunkingService.MinimumChunkSize or > IChunkingService.MaximumChunkSize)
        {
            throw new ArgumentOutOfRangeException(nameof(chunkSize), chunkSize, $"Chunk size must be between {IChunkingService.MinimumChunkSize} and {IChunkingService.MaximumChunkSize} bytes.");
        }

        ct.ThrowIfCancellationRequested();

        await using var stream = new FileStream(
            filePath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: 1,
            FileOptions.Asynchronous | FileOptions.SequentialScan);
        using var fileHash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = ArrayPool<byte>.Shared.Rent(chunkSize);
        var chunks = new List<FileChunkInfo>();
        long offset = 0;

        try
        {
            var endOfStream = false;

            while (!endOfStream)
            {
                var bytesRead = 0;

                while (bytesRead < chunkSize)
                {
                    var read = await stream.ReadAsync(buffer.AsMemory(bytesRead, chunkSize - bytesRead), ct);

                    if (read == 0)
                    {
                        endOfStream = true;
                        break;
                    }

                    bytesRead += read;
                }

                if (bytesRead == 0)
                {
                    break;
                }

                fileHash.AppendData(buffer.AsSpan(0, bytesRead));
                var chunkHash = SHA256.HashData(buffer.AsSpan(0, bytesRead));
                chunks.Add(new FileChunkInfo(
                    chunks.Count,
                    offset,
                    bytesRead,
                    Convert.ToHexString(chunkHash).ToLowerInvariant()));
                offset += bytesRead;
            }

            var fullFileHash = Convert.ToHexString(fileHash.GetHashAndReset()).ToLowerInvariant();
            return new FileChunkingResult(fullFileHash, chunks.AsReadOnly());
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer, clearArray: true);
        }
    }
}

using System.Buffers;
using System.Security.Cryptography;
using SaveLink.Core.Services;

namespace SaveLink.Tests;

public sealed class FileChunkingServiceTests : IAsyncLifetime
{
    private const int ChunkSize = 65536;
    private readonly string _temporaryDirectory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));

    public Task InitializeAsync()
    {
        Directory.CreateDirectory(_temporaryDirectory);
        return Task.CompletedTask;
    }

    public Task DisposeAsync()
    {
        Directory.Delete(_temporaryDirectory, recursive: true);
        return Task.CompletedTask;
    }

    [Fact]
    public async Task ChunkFileAsync_ReconstructedChunksMatchOriginalSha256()
    {
        var sourcePath = Path.Combine(_temporaryDirectory, "source.bin");
        var reconstructedPath = Path.Combine(_temporaryDirectory, "reconstructed.bin");
        var fileLength = ChunkSize * 2 + 19;
        await CreateFileAsync(sourcePath, fileLength);
        var service = new FileChunkingService();

        var result = await service.ChunkFileAsync(sourcePath, ChunkSize);

        Assert.Equal(3, result.Chunks.Count);
        Assert.Collection(
            result.Chunks,
            chunk => Assert.Equal((0, 0L, ChunkSize), (chunk.ChunkIndex, chunk.Offset, chunk.Length)),
            chunk => Assert.Equal((1, (long)ChunkSize, ChunkSize), (chunk.ChunkIndex, chunk.Offset, chunk.Length)),
            chunk => Assert.Equal((2, (long)ChunkSize * 2, 19), (chunk.ChunkIndex, chunk.Offset, chunk.Length)));

        using var reconstructedHash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = ArrayPool<byte>.Shared.Rent(ChunkSize);
        long reconstructedLength = 0;

        try
        {
            await using var source = new FileStream(sourcePath, FileMode.Open, FileAccess.Read, FileShare.Read, bufferSize: 1, FileOptions.Asynchronous | FileOptions.SequentialScan);
            await using var reconstructed = new FileStream(reconstructedPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, bufferSize: 1, FileOptions.Asynchronous | FileOptions.SequentialScan);

            foreach (var chunk in result.Chunks)
            {
                source.Position = chunk.Offset;
                using var chunkHash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                var remaining = chunk.Length;

                while (remaining > 0)
                {
                    var read = await source.ReadAsync(buffer.AsMemory(0, Math.Min(remaining, buffer.Length)));
                    Assert.True(read > 0);
                    await reconstructed.WriteAsync(buffer.AsMemory(0, read));
                    reconstructedHash.AppendData(buffer.AsSpan(0, read));
                    chunkHash.AppendData(buffer.AsSpan(0, read));
                    remaining -= read;
                    reconstructedLength += read;
                }

                Assert.Equal(chunk.Sha256, Convert.ToHexString(chunkHash.GetHashAndReset()).ToLowerInvariant());
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer, clearArray: true);
        }

        var reconstructedSha256 = Convert.ToHexString(reconstructedHash.GetHashAndReset()).ToLowerInvariant();
        await using var original = new FileStream(sourcePath, FileMode.Open, FileAccess.Read, FileShare.Read);
        var originalSha256 = Convert.ToHexString(await SHA256.HashDataAsync(original)).ToLowerInvariant();
        await using var reconstructedFile = new FileStream(reconstructedPath, FileMode.Open, FileAccess.Read, FileShare.Read);
        var reconstructedFileSha256 = Convert.ToHexString(await SHA256.HashDataAsync(reconstructedFile)).ToLowerInvariant();

        Assert.Equal(fileLength, reconstructedLength);
        Assert.Equal(originalSha256, result.FileSha256);
        Assert.Equal(originalSha256, reconstructedSha256);
        Assert.Equal(originalSha256, reconstructedFileSha256);
    }

    [Fact]
    public async Task ChunkFileAsync_LargeFile_ProcessesAllChunksAndMatchesSha256()
    {
        var filePath = Path.Combine(_temporaryDirectory, "large.bin");
        var fileLength = 101 * 1024 * 1024;
        await CreateFileAsync(filePath, fileLength);
        var service = new FileChunkingService();

        var result = await service.ChunkFileAsync(filePath);

        await using var source = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
        var expectedHash = Convert.ToHexString(await SHA256.HashDataAsync(source)).ToLowerInvariant();

        Assert.Equal(808, result.Chunks.Count);
        Assert.Equal((long)fileLength, result.Chunks.Sum(chunk => (long)chunk.Length));
        Assert.Equal(expectedHash, result.FileSha256);
    }

    [Fact]
    public async Task ChunkFileAsync_EmptyFile_ReturnsSha256OfEmptyContent()
    {
        var filePath = Path.Combine(_temporaryDirectory, "empty.bin");
        await File.WriteAllBytesAsync(filePath, []);
        var service = new FileChunkingService();

        var result = await service.ChunkFileAsync(filePath, ChunkSize);

        Assert.Empty(result.Chunks);
        Assert.Equal("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855", result.FileSha256);
    }

    [Theory]
    [InlineData(65535)]
    [InlineData(262145)]
    public async Task ChunkFileAsync_ChunkSizeOutsideSupportedRange_Throws(int chunkSize)
    {
        var service = new FileChunkingService();

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => service.ChunkFileAsync("unused.bin", chunkSize));
    }

    private async Task CreateFileAsync(string filePath, int length)
    {
        var buffer = ArrayPool<byte>.Shared.Rent(ChunkSize);
        var bytesWritten = 0;

        try
        {
            await using var stream = new FileStream(filePath, FileMode.CreateNew, FileAccess.Write, FileShare.None, bufferSize: 1, FileOptions.Asynchronous | FileOptions.SequentialScan);

            while (bytesWritten < length)
            {
                var count = Math.Min(buffer.Length, length - bytesWritten);

                for (var index = 0; index < count; index++)
                {
                    buffer[index] = (byte)((bytesWritten + index) % 251);
                }

                await stream.WriteAsync(buffer.AsMemory(0, count));
                bytesWritten += count;
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer, clearArray: true);
        }
    }
}

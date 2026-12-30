namespace ReedSolomon.NET.Sample.Storage;

/// <summary>
/// A file with the name of a shard, and what its header says.
/// </summary>
/// <param name="Index">The shard number in the filename.</param>
/// <param name="State">Whether the header is good.</param>
/// <param name="Set">The set the shard belongs to, or null when the header does not say it.</param>
/// <param name="Reader">The open file, or null when it cannot be read or is another shard.</param>
internal sealed record OpenedShard(int Index, ShardState State, ShardMetadata? Set, ShardReader? Reader)
{
    public static async Task<OpenedShard> OpenAsync(int index, string path, CancellationToken cancellationToken)
    {
        ShardReader? reader = null;
        try
        {
            var file = SharedFile.OpenHandle(path);
            reader = new ShardReader(file);
            var header = await reader.ReadHeaderAsync(cancellationToken);
            if (header.ShardIndex == index)
            {
                return new OpenedShard(index, ShardState.Ok, header.Set, reader);
            }

            reader.Dispose();

            return new OpenedShard(index, ShardState.Corrupt, Set: null, Reader: null);
        }
        catch (InvalidDataException)
        {
            // The chunks have their own checksums, so they can still be good.
            return new OpenedShard(index, ShardState.Corrupt, Set: null, reader);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            reader?.Dispose();

            return new OpenedShard(index, ShardState.Unreadable, Set: null, Reader: null);
        }
        catch
        {
            reader?.Dispose();
            throw;
        }
    }
}

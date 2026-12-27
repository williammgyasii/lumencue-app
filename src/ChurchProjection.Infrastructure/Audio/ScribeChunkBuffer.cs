namespace ChurchProjection.Infrastructure.Audio;

/// <summary>
/// Groups the microphone's small pieces of 16-bit mono PCM into chunks of about 100 ms before they
/// are sent to Scribe, which asks for 0.1–1 s chunks and closes the connection (queue_overflow)
/// when it gets too many messages at once.
/// </summary>
public sealed class ScribeChunkBuffer(int sampleRate, int chunkMs = 100)
{
    private readonly int _chunkBytes = sampleRate * chunkMs / 1000 * 2;
    private readonly MemoryStream _pending = new();

    public IReadOnlyList<byte[]> Add(byte[] pcm)
    {
        _pending.Write(pcm);
        if (_pending.Length < _chunkBytes) return [];

        var buffered = _pending.ToArray();
        var chunks = new List<byte[]>();
        var offset = 0;
        for (; offset + _chunkBytes <= buffered.Length; offset += _chunkBytes)
            chunks.Add(buffered[offset..(offset + _chunkBytes)]);

        _pending.SetLength(0);
        _pending.Write(buffered, offset, buffered.Length - offset);
        return chunks;
    }

    public byte[]? Flush()
    {
        if (_pending.Length == 0) return null;
        var tail = _pending.ToArray();
        _pending.SetLength(0);
        return tail;
    }
}

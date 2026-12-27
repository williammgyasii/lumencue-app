using ChurchProjection.Infrastructure.Audio;
using Xunit;

namespace ChurchProjection.Parsing.Tests;

public class ScribeChunkBufferTests
{
    // 48 kHz mono 16-bit: the Scarlett hands over 512 frames (about 10.7 ms) at a time.
    private const int SampleRate = 48000;
    private static byte[] MicPiece(byte fill = 1) => Enumerable.Repeat(fill, 512 * 2).ToArray();

    [Fact]
    public void When_mic_pieces_arrive_then_nothing_is_sent_until_100_ms_has_built_up()
    {
        var buffer = new ScribeChunkBuffer(SampleRate);

        var sent = Enumerable.Range(0, 9).SelectMany(_ => buffer.Add(MicPiece())).ToList();

        Assert.Empty(sent);
    }

    [Fact]
    public void When_100_ms_has_built_up_then_one_chunk_of_exactly_100_ms_is_sent()
    {
        var buffer = new ScribeChunkBuffer(SampleRate);

        var sent = Enumerable.Range(0, 10).SelectMany(_ => buffer.Add(MicPiece())).ToList();

        var chunk = Assert.Single(sent);
        Assert.Equal(SampleRate / 10 * 2, chunk.Length);
    }

    [Fact]
    public void When_a_second_of_speech_arrives_then_about_ten_messages_go_out_not_ninety_four()
    {
        var buffer = new ScribeChunkBuffer(SampleRate);

        var sent = Enumerable.Range(0, 94).SelectMany(_ => buffer.Add(MicPiece())).ToList();

        Assert.Equal(10, sent.Count);
    }

    [Fact]
    public void When_the_speaker_pauses_then_the_leftover_audio_is_sent_at_once()
    {
        var buffer = new ScribeChunkBuffer(SampleRate);
        buffer.Add(MicPiece());
        buffer.Add(MicPiece());

        var tail = buffer.Flush();

        Assert.NotNull(tail);
        Assert.Equal(2 * 512 * 2, tail.Length);
        Assert.Null(buffer.Flush());
    }

    [Fact]
    public void When_audio_is_grouped_then_no_sample_is_lost_or_reordered()
    {
        var buffer = new ScribeChunkBuffer(SampleRate);
        var pieces = Enumerable.Range(0, 25).Select(i => MicPiece((byte)i)).ToList();

        var sent = pieces.SelectMany(buffer.Add).ToList();
        if (buffer.Flush() is { } tail) sent.Add(tail);

        Assert.Equal(pieces.SelectMany(p => p), sent.SelectMany(c => c));
    }
}

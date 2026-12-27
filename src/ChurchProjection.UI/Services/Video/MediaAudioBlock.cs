namespace ChurchProjection.UI.Services.Video;

/// <summary>
/// A short run of a live clip's sound, due now. Planar floats where 1.0 is full scale: channel c starts
/// at <c>c * Stride</c>. The buffer is reused, so a listener copies what it wants to keep.
/// </summary>
public readonly record struct MediaAudioBlock(float[] Samples, int Stride, int Frames, int Channels, int SampleRate);

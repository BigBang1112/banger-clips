namespace BangerClips.Core.Jobs;

/// <param name="VideoMaxBitrate">Bits per second the video may average, or null to encode for quality alone.</param>
/// <param name="AudioBitrate">Bits per second for each AAC audio stream, or null to copy the audio unchanged.</param>
/// <param name="Threads">
/// Decoder and encoder threads, or null to let FFmpeg choose. The multithreaded ffmpeg.wasm core has a fixed pool of
/// threads, so it must not be left to choose from the device's cores.
/// </param>
public sealed record EncodeSettings(long? VideoMaxBitrate, long? AudioBitrate, int? Threads);

namespace BangerClips.Core.Media;

/// <param name="IsAttachedPicture">Cover art stored as a one-frame video stream, which re-encoding leaves out.</param>
public sealed record MediaStreamInfo(
    int Index,
    string CodecType,
    string? CodecName,
    int? Width,
    int? Height,
    double? FrameRate = null,
    bool IsAttachedPicture = false)
{
    public bool IsVideo => CodecType == "video" && !IsAttachedPicture;

    public bool IsAudio => CodecType == "audio";
}

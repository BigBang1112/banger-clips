namespace BangerClips.Core.Media;

public sealed record MediaStreamInfo(int Index, string CodecType, string? CodecName, int? Width, int? Height);

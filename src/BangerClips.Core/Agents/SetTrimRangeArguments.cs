namespace BangerClips.Core.Agents;

public sealed record SetTrimRangeArguments(Guid ClipId, long StartMilliseconds, long EndMilliseconds);

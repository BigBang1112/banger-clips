namespace BangerClips.Core;

public sealed record EditorClip(Guid Id, string Name, long DurationMilliseconds, TrimRange DraftRange);

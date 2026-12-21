namespace BangerClips.Core.Agents;

public sealed record PrepareExportArguments(Guid ClipId, CutMode Mode, long? MaximumBytes = null);

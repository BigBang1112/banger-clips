using BangerClips.Core.Jobs;

namespace BangerClips.Desktop.Bridge;

internal sealed record RunJobPayload(FfmpegJob Job, string InputFileId);

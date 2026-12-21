using BangerClips.Core.Jobs;

namespace BangerClips.Desktop.Bridge;

internal sealed record JobOutcomeResult(string Status, JobResult? Result);

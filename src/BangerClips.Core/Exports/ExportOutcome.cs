using BangerClips.Core.Jobs;

namespace BangerClips.Core.Exports;

/// <param name="File">The verified export, or null when the export failed.</param>
/// <param name="Method">How the export was made, which differs from the plan when a copy had to be re-encoded to fit.</param>
/// <param name="Failure">Why the export failed, worded for the user.</param>
/// <param name="Log">The end of the last FFmpeg log, for failures.</param>
public sealed record ExportOutcome(
    JobOutputFile? File,
    string FileName,
    ExportMethod Method,
    int EncodeAttempts,
    string? Failure,
    string Log)
{
    public bool Succeeded => File is not null;
}

using System.Text.Json.Serialization;

namespace BangerClips.Core.Jobs;

/// <param name="KeepsFullLog">
/// Whether the result's log holds every line FFmpeg wrote, for jobs whose findings only appear there, such as the
/// detection filters. Otherwise the log keeps only the last lines, for failures.
/// </param>
public sealed record FfmpegJob(FfmpegTool Tool, IReadOnlyList<JobArgument> Arguments, bool KeepsFullLog = false)
{
    [JsonIgnore]
    public IEnumerable<string> TextOutputs => OutputsOf(JobArgumentKind.TextOutput);

    [JsonIgnore]
    public IEnumerable<string> FileOutputs => OutputsOf(JobArgumentKind.FileOutput);

    private IEnumerable<string> OutputsOf(JobArgumentKind kind) =>
        Arguments.Where(argument => argument.Kind == kind).Select(argument => argument.Value);
}

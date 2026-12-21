using System.Text.Json.Serialization;

namespace BangerClips.Core.Jobs;

public sealed record FfmpegJob(FfmpegTool Tool, IReadOnlyList<JobArgument> Arguments)
{
    [JsonIgnore]
    public IEnumerable<string> TextOutputs => OutputsOf(JobArgumentKind.TextOutput);

    [JsonIgnore]
    public IEnumerable<string> FileOutputs => OutputsOf(JobArgumentKind.FileOutput);

    private IEnumerable<string> OutputsOf(JobArgumentKind kind) =>
        Arguments.Where(argument => argument.Kind == kind).Select(argument => argument.Value);
}

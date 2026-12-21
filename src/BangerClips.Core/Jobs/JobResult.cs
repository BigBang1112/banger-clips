namespace BangerClips.Core.Jobs;

public sealed record JobResult(
    int ExitCode,
    IReadOnlyDictionary<string, string> TextOutputs,
    IReadOnlyList<JobOutputFile> Files,
    string Log)
{
    public bool Succeeded => ExitCode == 0;
}

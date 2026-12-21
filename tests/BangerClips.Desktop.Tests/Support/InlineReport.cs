namespace BangerClips.Desktop.Tests.Support;

/// <summary>Reports on the calling thread, unlike <see cref="Progress{T}"/>, so tests see every report before the job ends.</summary>
internal sealed class InlineReport(Action<TimeSpan> report) : IProgress<TimeSpan>
{
    public void Report(TimeSpan value) => report(value);
}

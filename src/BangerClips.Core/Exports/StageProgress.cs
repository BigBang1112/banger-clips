namespace BangerClips.Core.Exports;

// Reports on the runner's thread; the caller's IProgress decides where its handler runs.
internal sealed class StageProgress(IProgress<ExportProgress> target, ExportStage stage, int attempt) : IProgress<TimeSpan>
{
    public void Report(TimeSpan value) => target.Report(new ExportProgress(stage, attempt, value));
}

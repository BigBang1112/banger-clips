using BangerClips.Core.Media;

namespace BangerClips.Core.Exports;

/// <param name="InputFileId">The runner's ID for the source file.</param>
/// <param name="MaximumBytes">The largest file the export may produce, or null for no limit.</param>
public sealed record ExportRequest(
    string InputFileId,
    string SourceName,
    MediaProbe Source,
    TrimRange Range,
    CutMode Mode,
    long? MaximumBytes);

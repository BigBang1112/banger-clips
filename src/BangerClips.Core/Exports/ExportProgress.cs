namespace BangerClips.Core.Exports;

/// <param name="Attempt">The encode attempt, counting from 1; 0 while copying.</param>
/// <param name="Written">How far into the export FFmpeg has written.</param>
public readonly record struct ExportProgress(ExportStage Stage, int Attempt, TimeSpan Written);

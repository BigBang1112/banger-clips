namespace BangerClips.Desktop.Updates;

/// <param name="Percent">How much of the update has downloaded, while it downloads.</param>
/// <param name="Problem">Why the last check or download failed, worded for the user.</param>
/// <param name="Revision">
/// Rises with every change, so the page can tell a newer status from an older one that arrives after it.
/// </param>
internal sealed record UpdateStatus(
    UpdateState State,
    string? CurrentVersion,
    bool ChecksEnabled,
    AvailableUpdate? Update = null,
    int? Percent = null,
    string? Problem = null,
    int Revision = 0);

namespace BangerClips.Web.Interop;

/// <summary>Where the desktop app is in updating itself.</summary>
/// <param name="State">
/// <c>notInstalled</c>, <c>idle</c>, <c>checking</c>, <c>upToDate</c>, <c>downloading</c>, <c>ready</c>, or <c>failed</c>.
/// </param>
/// <param name="Revision">Rises with every change; a status with a lower one is older than the one shown.</param>
public sealed record UpdateStatus(
    string State,
    string? CurrentVersion,
    bool ChecksEnabled,
    AvailableUpdate? Update = null,
    int? Percent = null,
    string? Problem = null,
    int Revision = 0)
{
    public bool IsBusy => State is "checking" or "downloading";
}

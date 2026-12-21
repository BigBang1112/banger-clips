namespace BangerClips.Desktop.Updates;

internal enum UpdateState
{
    /// <summary>Run from a build or publish folder, which has nothing to update.</summary>
    NotInstalled,
    Idle,
    Checking,
    UpToDate,
    Downloading,

    /// <summary>Downloaded; it installs when the app quits, or now if the user restarts.</summary>
    Ready,
    Failed,
}

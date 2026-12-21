namespace BangerClips.Core.Exports;

public enum ExportMethod
{
    /// <summary>Copies the original packets; falls back to <see cref="EncodeToFit"/> if the copy exceeds the limit.</summary>
    StreamCopy,

    /// <summary>Re-encodes the video for exact cut points and copies the audio.</summary>
    Encode,

    /// <summary>Re-encodes video and audio at bitrates that fit the size limit, retrying when the file comes out larger.</summary>
    EncodeToFit
}

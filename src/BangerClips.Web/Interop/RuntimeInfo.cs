namespace BangerClips.Web.Interop;

/// <param name="Core">The ffmpeg.wasm core (<c>core</c> or <c>core-mt</c>), or <c>native</c> in the desktop app.</param>
public sealed record RuntimeInfo(bool CrossOriginIsolated, string Core)
{
    public bool IsNative => Core == "native";

    public string Description => Core switch
    {
        "native" => "FFmpeg runs natively on this device.",
        "core-mt" => "FFmpeg runs on this device, multithreaded.",
        _ => "FFmpeg runs on this device, single-threaded."
    };
}

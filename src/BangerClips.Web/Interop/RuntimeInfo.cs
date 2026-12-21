namespace BangerClips.Web.Interop;

/// <param name="Core">The ffmpeg.wasm core (<c>core</c> or <c>core-mt</c>), or <c>native</c> in the desktop app.</param>
/// <param name="AgentTransport">How agents reach the editor: <c>webmcp</c>, <c>desktop</c> (the MCP companion), or <c>none</c>.</param>
public sealed record RuntimeInfo(bool CrossOriginIsolated, string Core, string AgentTransport = "none")
{
    public bool IsNative => Core == "native";

    // The multithreaded core starts a fixed pool of 32 threads; FFmpeg would otherwise size its decoder and encoder
    // threads from the device's cores and can exhaust the pool, which hangs the job. Four keeps well inside it.
    public int? EncoderThreads => Core == "core-mt" ? 4 : null;

    public string Description => Core switch
    {
        "native" => "FFmpeg runs natively on this device.",
        "core-mt" => "FFmpeg runs on this device, multithreaded.",
        _ => "FFmpeg runs on this device, single-threaded."
    };
}

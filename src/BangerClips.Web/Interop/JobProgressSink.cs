using Microsoft.JSInterop;

namespace BangerClips.Web.Interop;

public sealed class JobProgressSink(IProgress<TimeSpan>? progress)
{
    [JSInvokable]
    public void Report(double outputMicroseconds)
    {
        // ffmpeg.wasm reports a placeholder near the largest 64-bit value before a pass has written anything.
        if (outputMicroseconds >= 0 && outputMicroseconds < TimeSpan.MaxValue.TotalMicroseconds)
        {
            progress?.Report(TimeSpan.FromMicroseconds(outputMicroseconds));
        }
    }
}

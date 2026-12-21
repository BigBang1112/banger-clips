using Microsoft.JSInterop;

namespace BangerClips.Web.Interop;

public sealed class JobProgressSink(IProgress<TimeSpan>? progress)
{
    [JSInvokable]
    public void Report(double outputMicroseconds)
    {
        if (outputMicroseconds >= 0)
        {
            progress?.Report(TimeSpan.FromMicroseconds(outputMicroseconds));
        }
    }
}

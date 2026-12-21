namespace BangerClips.Web.Interop;

public sealed record RuntimeInfo(bool CrossOriginIsolated, string Core)
{
    public bool IsMultithreaded => Core == "core-mt";
}

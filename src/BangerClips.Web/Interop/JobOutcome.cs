using System.Text.Json;

namespace BangerClips.Web.Interop;

/// <param name="Result">A <see cref="BangerClips.Core.Jobs.JobResult"/>, read with its generated serializer.</param>
public sealed record JobOutcome(string Status, JsonElement? Result)
{
    public bool Cancelled => Status == "cancelled";
}

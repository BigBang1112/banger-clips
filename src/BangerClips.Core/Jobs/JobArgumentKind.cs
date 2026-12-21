using System.Text.Json.Serialization;

namespace BangerClips.Core.Jobs;

[JsonConverter(typeof(JsonStringEnumConverter<JobArgumentKind>))]
public enum JobArgumentKind
{
    Literal,
    Input,
    TextOutput,
    FileOutput
}

using System.Text.Json;
using System.Text.Json.Serialization;

namespace BangerClips.Core.Jobs;

// Runners receive jobs and return results as JSON. Generated metadata keeps that working once trimming has removed
// the constructor parameter names that reflection-based serialization needs.
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(FfmpegJob))]
[JsonSerializable(typeof(JobResult))]
public sealed partial class JobsJsonContext : JsonSerializerContext;

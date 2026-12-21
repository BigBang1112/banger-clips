using System.Text.Json;
using System.Text.Json.Serialization;

namespace BangerClips.Desktop.Updates;

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(StoredSettings))]
internal sealed partial class UpdateSettingsJsonContext : JsonSerializerContext;

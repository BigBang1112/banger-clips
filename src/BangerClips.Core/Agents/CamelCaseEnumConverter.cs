using System.Text.Json;
using System.Text.Json.Serialization;

namespace BangerClips.Core.Agents;

/// <summary>Writes enum values as the camelCase names the tool schemas list, and refuses numbers.</summary>
public sealed class CamelCaseEnumConverter<TEnum>() : JsonStringEnumConverter<TEnum>(JsonNamingPolicy.CamelCase, allowIntegerValues: false)
    where TEnum : struct, Enum;

using System.Text.Json;
using System.Text.Json.Serialization;

namespace Yarchess.Core.Data;

// Source-generated JSON keeps the browser build trimmable (no reflection over these types).

[JsonSerializable(typeof(PlayerProfile))]
[JsonSerializable(typeof(Dictionary<string, Dictionary<string, Dictionary<string, double>>>))]
internal sealed partial class ProfileJsonContext : JsonSerializerContext;

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    PropertyNameCaseInsensitive = true,
    ReadCommentHandling = JsonCommentHandling.Skip,
    AllowTrailingCommas = true,
    WriteIndented = true)]
[JsonSerializable(typeof(BotConfig))]
internal sealed partial class ConfigJsonContext : JsonSerializerContext;

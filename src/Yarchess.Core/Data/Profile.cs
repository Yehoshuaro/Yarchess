using System.Text.Json;
using System.Text.Json.Serialization;

namespace Yarchess.Core.Data;

public sealed class PhaseProfile
{
    [JsonPropertyName("moves")] public int Moves { get; set; }
    [JsonPropertyName("cpl_quantiles")] public Dictionary<string, double> CplQuantiles { get; set; } = new();
    [JsonPropertyName("blunders_per_100_moves")] public double BlundersPer100Moves { get; set; }
    [JsonPropertyName("mean_acc")] public double MeanAccuracy { get; set; }
}

public sealed class StyleProfile
{
    [JsonPropertyName("games")] public int Games { get; set; }
    [JsonPropertyName("checks_per_100_moves")] public double ChecksPer100 { get; set; }
    [JsonPropertyName("captures_per_100_moves")] public double CapturesPer100 { get; set; }
    [JsonPropertyName("early_queen_moves_per_game")] public double EarlyQueenPerGame { get; set; }
    [JsonPropertyName("long_castle_share")] public double LongCastleShare { get; set; }
    [JsonPropertyName("sound_sacrifices_per_game")] public double SacrificesPerGame { get; set; }
    [JsonPropertyName("avg_plies")] public double AvgPlies { get; set; }
}

public sealed class LevelProfile
{
    [JsonPropertyName("profile")] public Dictionary<string, PhaseProfile> Phases { get; set; } = new();
    [JsonPropertyName("style")] public StyleProfile Style { get; set; } = new();
}

/// <summary>Anonymised player profile (data/profile.json): error distributions, style, opening book.</summary>
public sealed class PlayerProfile
{
    [JsonPropertyName("source")] public string Source { get; set; } = "";
    [JsonPropertyName("prime")] public LevelProfile Prime { get; set; } = new();
    [JsonPropertyName("regular")] public LevelProfile Regular { get; set; } = new();
    [JsonPropertyName("opening_book_uci")] public Dictionary<string, Dictionary<string, Dictionary<string, double>>> OpeningBook { get; set; } = new();
    [JsonPropertyName("target_metrics")] public Dictionary<string, double> TargetMetrics { get; set; } = new();

    public LevelProfile Level(string name) => name.Equals("regular", StringComparison.OrdinalIgnoreCase) ? Regular : Prime;

    public static PlayerProfile Load(string path) => Parse(File.ReadAllText(path));
    public static PlayerProfile Parse(string json) =>
        JsonSerializer.Deserialize(json, ProfileJsonContext.Default.PlayerProfile) ?? throw new InvalidDataException("profile");
}

using System.Text.Json;
using Yarchess.Core.Humanizer;

namespace Yarchess.Core.Data;

/// <summary>Tunable settings (data/yarchess.json).</summary>
public sealed class BotConfig
{
    public string[] Players { get; set; } = ["Me"];
    public string Level { get; set; } = "prime";
    public int Depth { get; set; } = 12;
    public int MultiPv { get; set; } = 8;
    public int BookMaxPly { get; set; } = 20;
    public double BookExponent { get; set; } = 0.8;
    public int OpeningFullmoves { get; set; } = 12;
    public int EndgameMaterial { get; set; } = 30;
    public StyleWeights Weights { get; set; } = new();
    /// <summary>Time factor and extra depth by move number (filled from the time-control profile).</summary>
    public List<TimeCurveSegment>? TimeCurve { get; set; }
    /// <summary>"Plenty of time" = remaining clock at least this share of the base time.</summary>
    public double RichTimeShare { get; set; } = 0.5;

    /// <summary>Per time control overrides: bullet, blitz, rapid, unlimited.</summary>
    public Dictionary<string, TimeControlProfile> TimeControls { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Copy of this config with the time-control overrides applied.</summary>
    public BotConfig ForTimeControl(string? tc)
    {
        var c = Clone();
        if (tc == null || !TimeControls.TryGetValue(tc, out var p)) return c;
        c.Depth = p.Depth ?? c.Depth;
        c.MultiPv = p.MultiPv ?? c.MultiPv;
        var w = c.Weights;
        w.CplScale = p.CplScale ?? w.CplScale;
        w.CplOffset = p.CplOffset ?? w.CplOffset;
        w.BlunderScale = p.BlunderScale ?? w.BlunderScale;
        w.OpeningMaxLoss = p.OpeningMaxLoss ?? w.OpeningMaxLoss;
        w.MateFindProbability = p.MateFindProbability ?? w.MateFindProbability;
        w.MateFindMaxMoves = p.MateFindMaxMoves ?? w.MateFindMaxMoves;
        w.StyleScale = p.StyleScale ?? w.StyleScale;
        c.TimeCurve = p.TimeCurve ?? c.TimeCurve;
        c.RichTimeShare = p.RichTimeShare ?? c.RichTimeShare;
        return c;
    }

    /// <summary>Copy that can be modified without touching this instance (time-control profiles are shared, read-only).</summary>
    public BotConfig Clone()
    {
        var c = (BotConfig)MemberwiseClone();
        c.Weights = Weights.Clone();
        return c;
    }

    public static BotConfig Load(string path) => File.Exists(path) ? Parse(File.ReadAllText(path)) : new();
    public static BotConfig Parse(string json) => JsonSerializer.Deserialize(json, ConfigJsonContext.Default.BotConfig) ?? new();

    public string ToJson() => JsonSerializer.Serialize(this, ConfigJsonContext.Default.BotConfig);
}

/// <summary>Strength settings for one time control (null = keep the base value).</summary>
public sealed class TimeControlProfile
{
    public int? Depth { get; set; }
    public int? MultiPv { get; set; }
    public double? CplScale { get; set; }
    public double? CplOffset { get; set; }
    public double? BlunderScale { get; set; }
    public double? OpeningMaxLoss { get; set; }
    public double? MateFindProbability { get; set; }
    public int? MateFindMaxMoves { get; set; }
    public double? StyleScale { get; set; }
    public List<TimeCurveSegment>? TimeCurve { get; set; }
    public double? RichTimeShare { get; set; }
}

/// <summary>From <see cref="FromMove"/> on: multiply think time, add search depth (more when the clock is rich).</summary>
public sealed class TimeCurveSegment
{
    public int FromMove { get; set; } = 1;
    public double TimeFactor { get; set; } = 1;
    public int DepthBonus { get; set; }
    public int RichDepthBonus { get; set; }
}

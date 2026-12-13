using Yarchess.Core.Data;

namespace Yarchess.Core.Match;

/// <summary>How long the bot spends on a move, so it behaves like a human on the clock.</summary>
public static class ThinkTime
{
    public const long UnlimitedEngineCapMs = 45_000;
    const long MinThinkMs = 120, MinEngineMs = 50;
    const double BulletMinMs = 200, BulletSpreadMs = 1800;
    const double UnlimitedMinMs = 600, UnlimitedSpreadMs = 1200;
    const double BlitzMovesLeft = 38, RapidMovesLeft = 34, IncrementUse = 0.9;
    const double RandomMin = 0.35, RandomSpread = 1.3;
    const double BookFactorBullet = 0.5, BookFactorSlow = 0.25;
    const long ScrambleMs = 20_000, PanicMs = 10_000;
    const double ScrambleShare = 1.0 / 12;

    /// <summary>Wall-clock "thinking" time for a move.</summary>
    public static long HumanMs(string tc, long remainingMs, int incSec, bool book, double curveFactor, Random rng)
    {
        double ms = tc switch
        {
            "bullet" => BulletMinMs + rng.NextDouble() * BulletSpreadMs,
            "unlimited" => UnlimitedMinMs + rng.NextDouble() * UnlimitedSpreadMs,
            "blitz" => (remainingMs / BlitzMovesLeft + incSec * 1000 * IncrementUse) * (RandomMin + rng.NextDouble() * RandomSpread),
            _ => (remainingMs / RapidMovesLeft + incSec * 1000 * IncrementUse) * (RandomMin + rng.NextDouble() * RandomSpread),
        };
        ms *= curveFactor;
        if (book) ms *= tc == "bullet" ? BookFactorBullet : BookFactorSlow;
        if (tc != "unlimited" && remainingMs < ScrambleMs) ms = Math.Min(ms, remainingMs * ScrambleShare);
        return (long)Math.Max(MinThinkMs, ms);
    }

    /// <summary>Upper bound for the engine search, derived from the clock.</summary>
    public static int EngineBudgetMs(string tc, long remainingMs, int incSec)
    {
        double budget = remainingMs / (tc == "bullet" ? 40.0 : 30.0) + incSec * 700;
        return (int)Math.Clamp(budget, MinEngineMs, Math.Max(MinEngineMs, remainingMs / 4));
    }

    /// <summary>Blunder-rate multiplier when the bot is short of time.</summary>
    public static double PressureBoost(long remainingMs) =>
        remainingMs < PanicMs ? 2.5 : remainingMs < ScrambleMs ? 1.6 : 1;

    /// <summary>Time factor and extra depth for a move number, from the time-control curve.</summary>
    public static (double TimeFactor, int DepthBonus) Curve(IReadOnlyList<TimeCurveSegment>? curve, int fullmove,
        long remainingMs, long baseMs, double richShare)
    {
        var seg = curve?.Where(s => s.FromMove <= fullmove).OrderBy(s => s.FromMove).LastOrDefault();
        if (seg == null) return (1, 0);
        bool rich = baseMs > 0 && remainingMs >= baseMs * richShare;
        return (seg.TimeFactor, rich ? Math.Max(seg.DepthBonus, seg.RichDepthBonus) : seg.DepthBonus);
    }
}

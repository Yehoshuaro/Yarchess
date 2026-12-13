namespace Yarchess.Core.Humanizer;

/// <summary>Log-weight bonuses added to a candidate's score. Positive = the bot likes it.</summary>
public sealed class StyleWeights
{
    public double Check { get; set; } = 0.35;
    public double Capture { get; set; } = 0.15;
    public double DiscoveredCheck { get; set; } = 0.8;
    public double KingZone { get; set; } = 0.2;
    public double Sacrifice { get; set; } = 0.9;
    public int SacrificeMaxLoss { get; set; } = 60;
    public double LongCastle { get; set; } = 1.5;
    public double ShortCastle { get; set; } = -0.8;
    public double EarlyQueen { get; set; } = 0.25;
    public double DoubledPawn { get; set; } = -0.8;
    /// <summary>Per extra attacker on the enemy king's zone (capped at +4).</summary>
    public double KingAttack { get; set; } = 0.15;
    /// <summary>Pawn advance next to the enemy king.</summary>
    public double PawnStorm { get; set; } = 0.25;
    /// <summary>Quiet backward move of a piece that was not under attack (passive play).</summary>
    public double Retreat { get; set; } = -0.25;
    /// <summary>"Troll mode" when the bot is winning by at least this much: eat everything, make extra queens, no hurry to mate.</summary>
    public int TrollAbove { get; set; } = 600;
    public double TrollCapture { get; set; } = 0.8;
    public double TrollPromotion { get; set; } = 1.5;
    /// <summary>Multiplies the mate-finding probability while trolling (mate in 1 is always played).</summary>
    public double TrollMateFactor { get; set; } = 0.4;

    /// <summary>On a blunder turn the target loss is drawn from this quantile window: a human slip, not the worst move.</summary>
    public double BlunderQuantileFrom { get; set; } = 0.90;
    public double BlunderQuantileTo { get; set; } = 0.97;

    /// <summary>Multiplies all style bonuses.</summary>
    public double StyleScale { get; set; } = 1.0;

    /// <summary>When the best eval is below this, attacking bonuses are multiplied (counterattack over defence).</summary>
    public int CounterattackBelow { get; set; } = -100;
    public double CounterattackMultiplier { get; set; } = 1.6;

    public double MateFindProbability { get; set; } = 0.9;
    public int MateFindMaxMoves { get; set; } = 3;

    public double SigmaMin { get; set; } = 12;
    public double SigmaFactor { get; set; } = 0.6;
    /// <summary>Multiplies sampled target loss; the main strength knob.</summary>
    public double CplScale { get; set; } = 1.0;
    /// <summary>Added to every sampled target. Compensates for discrete MultiPV gaps without fattening the blunder tail.</summary>
    public double CplOffset { get; set; } = 0;

    /// <summary>A move is a blunder when the win chance drops by at least this many percentage points.</summary>
    public double BlunderWinDrop { get; set; } = 10;
    /// <summary>Multiplies the profile's blunders-per-100-moves for each phase.</summary>
    public double BlunderScale { get; set; } = 1.0;
    /// <summary>false = never blunder in the opening phase.</summary>
    public bool OpeningBlunders { get; set; } = false;
    /// <summary>Cap on the target loss in the opening (small inaccuracies only).</summary>
    public double OpeningMaxLoss { get; set; } = 40;

    public StyleWeights Clone() => (StyleWeights)MemberwiseClone();
}

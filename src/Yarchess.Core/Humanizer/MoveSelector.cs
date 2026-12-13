using Yarchess.Core.Chess;
using Yarchess.Core.Engine;

namespace Yarchess.Core.Humanizer;

/// <param name="Source">book | engine | mate | forced</param>
public sealed record Decision(string Move, string Source, double TargetCpl, int Loss, int BestEval, int ChosenEval, bool Blunder = false)
{
    public string Comment => Source switch
    {
        "book" => "book",
        "mate" => "mate seen",
        "forced" => "forced",
        _ => $"loss {Loss}cp" + (Blunder ? ", blunder" : ""),
    };
}

/// <summary>Error model for one game phase: distribution of normal losses + blunder frequency.</summary>
public sealed record PhaseModel(Phase Phase, CplSampler Sampler, double BlunderRate);

/// <summary>
/// Picks among engine candidates. Each move first decides whether it is a blunder turn
/// (frequency from the player's profile, never in the opening by default). Normal turns
/// only consider moves that keep the win chance; the target loss is drawn from the
/// player's quantiles, then a Gaussian preference around it is combined with style bonuses.
/// </summary>
public sealed class MoveSelector(StyleWeights w)
{
    /// <summary>Queen moves before this ply count as an "early queen".</summary>
    public const int EarlyQueenPlies = 20;
    const int MinKingAttackDelta = -2, MaxKingAttackDelta = 4;

    public StyleWeights Weights => w;


    /// <param name="blunderBoost">Multiplies the blunder rate (e.g. time pressure).</param>
    public Decision Choose(Board board, IReadOnlyList<Candidate> cands, PhaseModel model, int ply, Random rng, double blunderBoost = 1)
    {
        if (cands.Count == 0) throw new ArgumentException("No candidates", nameof(cands));
        var best = cands[0];
        if (cands.Count == 1) return new(best.Move, "forced", 0, 0, best.Eval, best.Eval);
        bool troll = best.Eval >= w.TrollAbove;
        if (best.Mate is int m && m > 0 && m <= w.MateFindMaxMoves
            && (m == 1 || rng.NextDouble() < w.MateFindProbability * (troll ? w.TrollMateFactor : 1)))
            return new(best.Move, "mate", 0, 0, best.Eval, best.Eval);

        double bestWin = Candidate.WinPercent(best.Eval);
        bool IsBlunder(Candidate c) => bestWin - Candidate.WinPercent(c.Eval) >= w.BlunderWinDrop;

        bool opening = model.Phase == Phase.Opening;
        double rate = opening && !w.OpeningBlunders ? 0 : model.BlunderRate * w.BlunderScale * blunderBoost;
        bool blunderTurn = rng.NextDouble() < rate;

        var pool = cands.Where(c => IsBlunder(c) == blunderTurn).ToList();
        if (pool.Count == 0) { pool = cands.Where(c => !IsBlunder(c)).ToList(); blunderTurn = false; }

        double target = blunderTurn
            ? model.Sampler.Inverse(w.BlunderQuantileFrom + (w.BlunderQuantileTo - w.BlunderQuantileFrom) * rng.NextDouble())
            : model.Sampler.Sample(rng) * w.CplScale + w.CplOffset;
        if (opening) target = Math.Min(target, w.OpeningMaxLoss);
        double sigma = Math.Max(w.SigmaMin, target * w.SigmaFactor);
        bool counter = best.Eval < w.CounterattackBelow;

        var logw = new double[pool.Count];
        for (int i = 0; i < pool.Count; i++)
        {
            int loss = Math.Max(0, best.Eval - pool[i].Eval);
            logw[i] = -Math.Pow(loss - target, 2) / (2 * sigma * sigma)
                      + StyleBonus(MoveFeatures.Analyze(board, pool[i].Move), loss, ply, counter, troll);
        }

        double max = logw.Max(), sum = 0;
        var p = logw.Select(x => { var e = Math.Exp(x - max); sum += e; return e; }).ToArray();
        double u = rng.NextDouble() * sum;
        int idx = 0;
        for (; idx < p.Length - 1; idx++) { u -= p[idx]; if (u <= 0) break; }

        var c = pool[idx];
        return new(c.Move, "engine", target, Math.Max(0, best.Eval - c.Eval), best.Eval, c.Eval, IsBlunder(c));
    }

    public double StyleBonus(MoveFeatures f, int loss, int ply, bool counterattack, bool troll = false)
    {
        double trollBonus = troll ? (f.Capture ? w.TrollCapture : 0) + (f.QueenPromotion ? w.TrollPromotion : 0) : 0;
        double aggr = (f.Check ? w.Check : 0) + (f.Capture ? w.Capture : 0)
                    + (f.DiscoveredCheck ? w.DiscoveredCheck : 0) + (f.NearEnemyKing ? w.KingZone : 0)
                    + (f.Sacrifice && loss <= w.SacrificeMaxLoss ? w.Sacrifice : 0);
        aggr += w.KingAttack * Math.Clamp(f.KingZoneAttackDelta, MinKingAttackDelta, MaxKingAttackDelta) + (f.PawnStorm ? w.PawnStorm : 0);
        if (counterattack) aggr *= w.CounterattackMultiplier;
        double total = aggr + (f.LongCastle ? w.LongCastle : 0) + (f.ShortCastle ? w.ShortCastle : 0)
                    + (f.QueenMove && ply < EarlyQueenPlies ? w.EarlyQueen : 0) + (f.CreatesDoubledPawn ? w.DoubledPawn : 0)
                    + (f.Retreat ? w.Retreat : 0) + trollBonus;
        return total * w.StyleScale;
    }
}

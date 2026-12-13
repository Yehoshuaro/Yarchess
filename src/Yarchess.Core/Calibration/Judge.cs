using Yarchess.Core.Chess;
using Yarchess.Core.Engine;

namespace Yarchess.Core.Calibration;

/// <summary>
/// Scores moves the same way the player's own games were scored, so the numbers are comparable:
/// Stockfish at a fixed depth, every position, mate = ±1000, loss clipped to [0, 1000].
/// </summary>
public sealed class Judge(IAnalysisEngine engine, int depth = Judge.DefaultDepth)
{
    public const int DefaultDepth = 12;
    public const int MateScore = 1000;
    /// <summary>A blunder drops the win chance by at least this many percentage points.</summary>
    public const double BlunderWinDrop = 20;

    public int Depth => depth;

    public static int Clip(Candidate c) =>
        c.Mate is int m ? (m > 0 ? MateScore : -MateScore) : Math.Clamp(c.Cp, -MateScore, MateScore);

    /// <summary>Evaluation from the side to move's point of view.</summary>
    public async Task<int> EvaluateAsync(Board b)
    {
        if (b.LegalMoves().Count == 0) return b.InCheck() ? -MateScore : 0;
        var lines = await engine.AnalyseAsync(b.ToFen(), 1, depth);
        return lines.Count == 0 ? 0 : Clip(lines[0]);
    }

    /// <param name="before">Eval before the move, mover's point of view.</param>
    /// <param name="after">Eval after the move, mover's point of view.</param>
    public static (int Loss, bool Blunder) Score(int before, int after) =>
        (Math.Clamp(before - after, 0, MateScore),
         Candidate.WinPercent(before) - Candidate.WinPercent(after) >= BlunderWinDrop);

    /// <summary>Scores every move of one side in a game played from the start position.</summary>
    public async Task<List<(int Loss, bool Blunder)>> ScoreGameAsync(IReadOnlyList<string> uci, bool sideWhite)
    {
        var evals = new int[uci.Count + 1];
        var b = Board.Start();
        evals[0] = await EvaluateAsync(b);
        for (int i = 0; i < uci.Count; i++)
        {
            b.MakeMove(uci[i]);
            evals[i + 1] = await EvaluateAsync(b);
        }
        var res = new List<(int, bool)>();
        for (int i = sideWhite ? 0 : 1; i < uci.Count; i += 2)
            res.Add(Score(evals[i], -evals[i + 1]));
        return res;
    }
}

public sealed record JudgeSummary(int Moves, double Acpl, double AcplStandardError, double BlundersPer100);

public sealed class JudgeAccumulator
{
    readonly List<int> _losses = [];
    int _blunders;

    public void Add(IEnumerable<(int Loss, bool Blunder)> moves)
    {
        foreach (var (loss, blunder) in moves)
        {
            _losses.Add(loss);
            if (blunder) _blunders++;
        }
    }

    public JudgeSummary Summary()
    {
        int n = _losses.Count;
        if (n == 0) return new(0, 0, 0, 0);
        double mean = _losses.Average();
        double sd = n > 1 ? Math.Sqrt(_losses.Sum(x => (x - mean) * (x - mean)) / (n - 1)) : 0;
        return new(n, mean, sd / Math.Sqrt(n), 100.0 * _blunders / n);
    }
}

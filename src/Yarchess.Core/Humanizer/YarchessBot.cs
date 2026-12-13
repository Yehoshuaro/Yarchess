using Yarchess.Core.Chess;
using Yarchess.Core.Data;
using Yarchess.Core.Engine;

namespace Yarchess.Core.Humanizer;

/// <summary>Book first, then humanized engine choice with phase-specific error profile.</summary>
public sealed class YarchessBot
{
    readonly IAnalysisEngine _engine;
    readonly OpeningBook _book;
    readonly BotConfig _cfg;
    readonly MoveSelector _selector;
    readonly Dictionary<Phase, PhaseModel> _models;
    readonly Random _rng;

    public YarchessBot(IAnalysisEngine engine, OpeningBook book, LevelProfile level, BotConfig cfg, int seed)
    {
        _engine = engine; _book = book; _cfg = cfg;
        _selector = new MoveSelector(cfg.Weights);
        _rng = new Random(seed);
        _models = new()
        {
            [Phase.Opening] = Model(level, Phase.Opening, "opening"),
            [Phase.Middlegame] = Model(level, Phase.Middlegame, "middlegame"),
            [Phase.Endgame] = Model(level, Phase.Endgame, "endgame"),
        };
    }

    static PhaseModel Model(LevelProfile l, Phase phase, string key) =>
        l.Phases.TryGetValue(key, out var p)
            ? new(phase, new CplSampler(p.CplQuantiles), p.BlundersPer100Moves / 100)
            : new(phase, new CplSampler(new Dictionary<string, double>()), 0);

    public PhaseModel ModelFor(Phase p) => _models[p];

    public Task NewGameAsync() => _engine.NewGameAsync();


    /// <param name="fromStart">false when the game started from a custom FEN (book is skipped).</param>
    /// <param name="movetimeMs">Time budget from the clock; 0 = depth only.</param>
    /// <param name="blunderBoost">Raises the blunder rate, e.g. when the bot is low on time.</param>
    public async Task<Decision> ThinkAsync(Board board, IReadOnlyList<string> history, bool fromStart = true, int movetimeMs = 0,
        CancellationToken ct = default, double blunderBoost = 1, int depthBonus = 0)
    {
        var legal = board.LegalMoves();
        if (legal.Count == 0) throw new InvalidOperationException("No legal moves");
        if (fromStart)
        {
            var bm = _book.Pick(board.WhiteToMove, history, _rng);
            if (bm != null && legal.Contains(bm)) return new(bm, "book", 0, 0, 0, 0);
        }
        var cands = (await _engine.AnalyseAsync(board.ToFen(), _cfg.MultiPv, _cfg.Depth + depthBonus, movetimeMs, ct)).Where(c => legal.Contains(c.Move)).ToList();
        if (cands.Count == 0) return new(legal[_rng.Next(legal.Count)], "forced", 0, 0, 0, 0);
        var phase = board.GetPhase(_cfg.OpeningFullmoves, _cfg.EndgameMaterial);
        return _selector.Choose(board, cands, _models[phase], history.Count, _rng, blunderBoost);
    }
}

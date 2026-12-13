using Yarchess.Core.Chess;
using Yarchess.Core.Data;
using Yarchess.Core.Engine;
using Yarchess.Core.Humanizer;

namespace Yarchess.Tests;

sealed class FakeEngine(Func<Board, IReadOnlyList<Candidate>> f) : IAnalysisEngine
{
    public Task<IReadOnlyList<Candidate>> AnalyseAsync(string fen, int multiPv, int depth, int movetimeMs = 0, CancellationToken ct = default) =>
        Task.FromResult(f(Board.FromFen(fen)));
    public Task NewGameAsync() => Task.CompletedTask;
    public void Dispose() { }
}

public class HumanizerTests
{
    static Dictionary<string, double> Q(double v) => new() { ["0.25"] = v, ["0.5"] = v, ["0.9"] = v, ["0.99"] = v };
    static PhaseModel M(double v, Phase ph = Phase.Middlegame, double blunderRate = 0) => new(ph, new CplSampler(Q(v)), blunderRate);
    static Candidate C(string m, int cp, int? mate = null) => new(m, cp, mate, [m]);

    [Fact]
    public void Sampler_inverse_cdf_hits_quantiles_and_is_monotonic()
    {
        var s = new CplSampler(new Dictionary<string, double> { ["0.25"] = 0, ["0.5"] = 19, ["0.75"] = 56, ["0.99"] = 375 });
        Assert.Equal(19, s.Inverse(0.5), 6);
        Assert.Equal(56, s.Inverse(0.75), 6);
        for (double u = 0.01; u < 1; u += 0.01) Assert.True(s.Inverse(u) >= s.Inverse(u - 0.01));
    }

    [Fact]
    public void Zero_target_prefers_best_move()
    {
        var sel = new MoveSelector(new StyleWeights());
        var cands = new[] { C("d2d4", 30), C("a2a3", -40), C("h2h4", -120) };
        var picks = Enumerable.Range(0, 300).Select(i => sel.Choose(Board.Start(), cands, M(0), 2, new Random(i)).Move);
        Assert.True(picks.Count(m => m == "d2d4") > 280);
    }

    static readonly Candidate[] Spread = [C("d2d4", 30), C("a2a3", -10), C("h2h4", -300)];

    [Fact]
    public void Normal_turn_never_blunders_even_with_large_target()
    {
        var sel = new MoveSelector(new StyleWeights());
        for (int i = 0; i < 200; i++)
        {
            var d = sel.Choose(Board.Start(), Spread, M(150), 2, new Random(i));
            Assert.False(d.Blunder);
            Assert.NotEqual("h2h4", d.Move);
        }
    }

    [Fact]
    public void Blunder_turns_follow_rate_and_are_off_in_opening()
    {
        var sel = new MoveSelector(new StyleWeights());
        int mid = Enumerable.Range(0, 1000).Count(i => sel.Choose(Board.Start(), Spread, M(20, Phase.Middlegame, 0.1), 2, new Random(i)).Blunder);
        Assert.InRange(mid, 60, 140);
        int open = Enumerable.Range(0, 1000).Count(i => sel.Choose(Board.Start(), Spread, M(20, Phase.Opening, 0.5), 2, new Random(i)).Blunder);
        Assert.Equal(0, open);
    }

    [Fact]
    public void Opening_target_is_capped()
    {
        var sel = new MoveSelector(new StyleWeights { OpeningMaxLoss = 25 });
        Assert.All(Enumerable.Range(0, 50), i => Assert.True(sel.Choose(Board.Start(), Spread, M(300, Phase.Opening), 2, new Random(i)).TargetCpl <= 25));
    }

    [Fact]
    public void Prefers_long_castle_when_equal()
    {
        var b = Board.FromFen("r3k2r/pppqbppp/2np1n2/4p3/4P3/2NP1N2/PPPQBPPP/R3K2R w KQkq - 0 8");
        var sel = new MoveSelector(new StyleWeights());
        var cands = new[] { C("e1g1", 20), C("e1c1", 18) };
        var picks = Enumerable.Range(0, 200).Select(i => sel.Choose(b, cands, M(0), 15, new Random(i)).Move);
        Assert.True(picks.Count(m => m == "e1c1") > 150);
    }

    [Fact]
    public void Finds_short_mate()
    {
        var sel = new MoveSelector(new StyleWeights { MateFindProbability = 1 });
        var d = sel.Choose(Board.Start(), [C("d1h5", 0, 1), C("e2e4", 50)], M(300), 30, new Random(1));
        Assert.Equal(("d1h5", "mate"), (d.Move, d.Source));
    }

    [Fact]
    public void Features_detect_check_capture_discovered_and_doubled()
    {
        var disc = Board.FromFen("4k3/8/8/8/8/8/4N3/4R1K1 w - - 0 1");
        var f = MoveFeatures.Analyze(disc, "e2c3");
        Assert.True(f.Check && f.DiscoveredCheck);
        var dbl = Board.FromFen("4k3/8/8/3p4/4P3/8/3P4/4K3 w - - 0 1");
        Assert.True(MoveFeatures.Analyze(dbl, "e4d5").Capture);
        Assert.True(MoveFeatures.Analyze(Board.FromFen("4k3/8/8/2p5/3P4/8/2P5/4K3 w - - 0 1"), "d4c5").CreatesDoubledPawn);
        Assert.True(MoveFeatures.Analyze(Board.FromFen("4k3/5p2/8/8/8/8/8/3QK3 w - - 0 1"), "d1d7").Check);
    }

    [Fact]
    public void Attack_features_king_zone_storm_and_retreat()
    {
        var b = Board.FromFen("r4rk1/ppp2ppp/8/8/8/3B4/PPPQ1PPP/R3K2R w KQ - 0 15");
        Assert.True(MoveFeatures.Analyze(b, "d2g5").KingZoneAttackDelta > 0);
        Assert.True(MoveFeatures.Analyze(b, "h2h4").PawnStorm);
        Assert.True(MoveFeatures.Analyze(b, "d3f1").Retreat);
        Assert.False(MoveFeatures.Analyze(b, "d3h7").Retreat);
    }

    [Fact]
    public void Troll_mode_prefers_promotion_over_quick_win_when_far_ahead()
    {
        var b = Board.FromFen("6k1/P7/8/8/8/8/5PPP/3R2K1 w - - 0 40");
        var sel = new MoveSelector(new StyleWeights { MateFindProbability = 0 });
        var cands = new[] { C("d1d8", 1200), C("a7a8q", 1190) };
        int promos = Enumerable.Range(0, 200).Count(i => sel.Choose(b, cands, M(0), 80, new Random(i)).Move == "a7a8q");
        Assert.True(promos > 120);
    }

    [Fact]
    public void Time_control_overrides_apply_without_touching_base()
    {
        var cfg = new BotConfig { Depth = 12 };
        cfg.TimeControls["rapid"] = new TimeControlProfile { Depth = 16, CplScale = 0.4 };
        var r = cfg.ForTimeControl("rapid");
        Assert.Equal((16, 0.4), (r.Depth, r.Weights.CplScale));
        Assert.Equal(12, cfg.Depth);
        Assert.Equal(12, cfg.ForTimeControl("nope").Depth);
    }

    [Fact]
    public void Sacrifice_heuristic_flags_hanging_bishop_on_h7()
    {
        var b = Board.FromFen("rnbq1rk1/ppp2ppp/3b1n2/3p4/3P4/3B1N2/PPP2PPP/RNBQ1RK1 w - - 0 7");
        Assert.True(MoveFeatures.Analyze(b, "d3h7").Sacrifice);
        Assert.False(MoveFeatures.Analyze(b, "b1c3").Sacrifice);
    }

    [Fact]
    public async Task Bot_is_reproducible_with_same_seed_and_varies_with_different_seed()
    {
        var engine = new FakeEngine(b => b.LegalMoves().Take(6).Select((m, i) => C(m, 40 - i * 15)).ToList());
        var level = new LevelProfile { Phases = { ["opening"] = new() { CplQuantiles = new() { ["0.5"] = 20, ["0.99"] = 200 } } } };
        level.Phases["middlegame"] = level.Phases["opening"];
        level.Phases["endgame"] = level.Phases["opening"];
        var cfg = new BotConfig();

        async Task<List<string>> Game(int seed)
        {
            var bot = new YarchessBot(engine, new OpeningBook(), level, cfg, seed);
            var b = Board.Start(); var h = new List<string>();
            for (int i = 0; i < 30 && b.LegalMoves().Count > 0; i++) { var m = (await bot.ThinkAsync(b, h)).Move; b.MakeMove(m); h.Add(m); }
            return h;
        }
        Assert.Equal(await Game(42), await Game(42));
        Assert.NotEqual(await Game(42), await Game(43));
    }

    [Fact]
    public async Task Book_move_is_played_before_engine()
    {
        var engine = new FakeEngine(_ => throw new Exception("engine must not be called"));
        var book = new OpeningBook();
        book.Add(true, "", "e2e4", 1);
        var bot = new YarchessBot(engine, book, new LevelProfile(), new BotConfig(), 1);
        var d = await bot.ThinkAsync(Board.Start(), []);
        Assert.Equal(("e2e4", "book"), (d.Move, d.Source));
    }

    [Fact]
    public void Game_state_takeback_and_repetition()
    {
        var g = Yarchess.Core.Match.GameState.FromMoves(["e2e4", "e7e5", "g1f3"]);
        g.Undo(2);
        Assert.Equal(["e2e4"], g.Uci);
        foreach (var m in new[] { "g8f6", "g1f3", "f6g8", "f3g1", "g8f6", "g1f3", "f6g8", "f3g1" }) g.Apply(m);
        Assert.Equal("threefold repetition", g.Status().Termination);
    }

    [Fact]
    public void Uci_info_line_parsing()
    {
        Assert.True(UciEngine.TryParseInfo("info depth 12 seldepth 18 multipv 3 score cp -25 nodes 1 pv e7e5 g1f3", out var i, out var c));
        Assert.Equal((3, "e7e5", -25), (i, c!.Move, c.Eval));
        Assert.True(UciEngine.TryParseInfo("info depth 5 multipv 1 score mate 2 pv d1h5", out _, out var m));
        Assert.Equal(1998, m!.Eval);
        Assert.False(UciEngine.TryParseInfo("info depth 9 score cp 10 lowerbound pv e2e4", out _, out _));
    }
}

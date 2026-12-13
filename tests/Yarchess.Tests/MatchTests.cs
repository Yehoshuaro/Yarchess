using Yarchess.Core.Chess;
using Yarchess.Core.Data;
using Yarchess.Core.Engine;
using Yarchess.Core.Humanizer;
using Yarchess.Core.Match;

namespace Yarchess.Tests;

public class MatchTests
{
    sealed class FakeTime { public long Now; }

    static ChessClock Clock(FakeTime t, TimeControl tc)
    {
        var c = new ChessClock(() => t.Now);
        c.Reset(tc);
        return c;
    }

    [Fact]
    public void Clock_starts_after_whites_first_move_and_adds_increment_from_second_move()
    {
        var t = new FakeTime();
        var c = Clock(t, TimeControl.Blitz);
        t.Now = 5_000;
        Assert.Equal(180_000, c.Remaining(true));          // not running before White's first move
        c.Press(pliesPlayed: 1, gameOver: false);          // 1. e4: no charge, no increment
        Assert.True(c.Running);
        t.Now = 8_000;
        c.Press(pliesPlayed: 2, gameOver: false);          // Black used 3 s, gets +2 s
        Assert.Equal(179_000, c.Remaining(false));
        t.Now = 18_000;
        Assert.Equal(170_000, c.Remaining(true));          // White's clock is running
    }

    [Fact]
    public void Clock_flag_and_stop()
    {
        var t = new FakeTime();
        var c = Clock(t, TimeControl.Bullet);
        c.Press(1, false);
        t.Now = 61_000;
        Assert.True(c.IsFlagFallen);
        c.Stop();
        Assert.False(c.Running);
        Assert.Equal(0, c.Remaining(false));
    }

    [Fact]
    public void Unlimited_clock_never_runs()
    {
        var t = new FakeTime();
        var c = Clock(t, TimeControl.Unlimited);
        c.Press(1, false);
        t.Now = 1_000_000;
        Assert.False(c.Running);
        Assert.False(c.IsFlagFallen);
    }

    static readonly List<TimeCurveSegment> RapidCurve =
    [
        new() { FromMove = 1, TimeFactor = 0.5 },
        new() { FromMove = 13, TimeFactor = 1.0 },
        new() { FromMove = 26, TimeFactor = 1.3, DepthBonus = 1, RichDepthBonus = 2 },
    ];

    [Theory]
    [InlineData(1, 0.5, 0)]
    [InlineData(12, 0.5, 0)]
    [InlineData(13, 1.0, 0)]
    [InlineData(25, 1.0, 0)]
    [InlineData(26, 1.3, 1)]
    public void Time_curve_by_move_number(int move, double factor, int depthBonus)
    {
        var (f, d) = ThinkTime.Curve(RapidCurve, move, remainingMs: 100_000, baseMs: 600_000, richShare: 0.5);
        Assert.Equal((factor, depthBonus), (f, d));
    }

    [Fact]
    public void Time_curve_gives_extra_depth_only_with_a_rich_clock_and_none_without_curve()
    {
        Assert.Equal(2, ThinkTime.Curve(RapidCurve, 30, remainingMs: 400_000, baseMs: 600_000, richShare: 0.5).DepthBonus);
        Assert.Equal((1.0, 0), ThinkTime.Curve(null, 30, 400_000, 600_000, 0.5));
    }

    [Fact]
    public void Think_time_follows_the_curve_and_speeds_up_in_a_scramble()
    {
        static long Ms(double factor, long rem) => ThinkTime.HumanMs("rapid", rem, 5, book: false, factor, new Random(7));
        Assert.Equal(Ms(1.0, 600_000) / 2.0, Ms(0.5, 600_000), 1.0);
        Assert.True(Ms(1.3, 600_000) > Ms(1.0, 600_000));
        Assert.True(Ms(1.3, 15_000) <= 15_000 / 12 + 1);
        long bullet = ThinkTime.HumanMs("bullet", 60_000, 0, false, 1, new Random(3));
        Assert.InRange(bullet, 200, 2000);
    }

    sealed class LegalFirstEngine : IAnalysisEngine
    {
        public Task<IReadOnlyList<Candidate>> AnalyseAsync(string fen, int multiPv, int depth, int movetimeMs = 0, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<Candidate>>(Board.FromFen(fen).LegalMoves().Take(3).Select((m, i) => new Candidate(m, 30 - i * 10, null, [m])).ToList());
        public Task NewGameAsync() => Task.CompletedTask;
        public void Dispose() { }
    }

    static GameSession Session(TimeControl tc, bool humanWhite, ChessClock clock)
    {
        var cfg = new BotConfig();
        var bot = new YarchessBot(new LegalFirstEngine(), new OpeningBook(), new LevelProfile(), cfg, seed: 1);
        return new GameSession(bot, cfg, tc, humanWhite, seed: 1, clock);
    }

    static readonly Func<long, CancellationToken, Task> NoDelay = (_, _) => Task.CompletedTask;

    [Fact]
    public async Task Session_plays_human_and_bot_moves_and_records_notes()
    {
        var s = Session(TimeControl.Unlimited, humanWhite: true, ChessClock.System());
        s.ApplyHuman("e2e4");
        Assert.True(await s.PlayBotMoveAsync(NoDelay, CancellationToken.None));
        Assert.Equal(2, s.Game.Uci.Count);
        Assert.Null(s.Notes[0]);
        Assert.NotNull(s.Notes[1]);
        Assert.True(s.HumanTurn);
    }

    [Fact]
    public async Task Session_takeback_restores_human_turn()
    {
        var s = Session(TimeControl.Unlimited, humanWhite: true, ChessClock.System());
        s.ApplyHuman("e2e4");
        await s.PlayBotMoveAsync(NoDelay, CancellationToken.None);
        s.Takeback();
        Assert.Empty(s.Game.Uci);
        Assert.Empty(s.Notes);
    }

    [Fact]
    public void Session_flag_fall_loses_unless_the_winner_cannot_mate()
    {
        var t = new FakeTime();
        var s = Session(TimeControl.Bullet, humanWhite: true, new ChessClock(() => t.Now));
        s.ApplyHuman("e2e4");
        t.Now = 61_000;
        Assert.True(s.CheckFlag());
        Assert.Equal(("1-0", GameSession.TimeTermination), (s.Result, s.Termination));   // Black (bot) flagged
    }

    [Fact]
    public void Resign_ends_the_game_for_the_human()
    {
        var s = Session(TimeControl.Blitz, humanWhite: false, ChessClock.System());
        s.Resign();
        Assert.Equal(("1-0", 0.0), (s.Result, s.HumanScore));
    }

    [Fact]
    public void Mating_material()
    {
        Assert.False(Board.FromFen("4k3/8/8/8/8/8/8/2B1K3 w - - 0 1").HasMatingMaterial(true));
        Assert.True(Board.FromFen("4k3/8/8/8/8/8/P7/4K3 w - - 0 1").HasMatingMaterial(true));
        Assert.True(Board.FromFen("4k3/8/8/8/8/8/8/2B1K3 w - - 0 1").IsInsufficientMaterial());
    }
}

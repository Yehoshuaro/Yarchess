using Yarchess.Core.Data;
using Yarchess.Core.Humanizer;

namespace Yarchess.Core.Match;

/// <summary>Engine verdict on one bot move (null for book moves).</summary>
public sealed record MoveNote(int Loss, bool Blunder);

/// <summary>
/// One human-vs-bot game: board, clock, human-like thinking time and end detection.
/// UI-independent, so the web page only renders it.
/// </summary>
public sealed class GameSession
{
    public const string ResignTermination = "resign";
    public const string TimeTermination = "time";
    public const string TimeVsInsufficientTermination = "time vs insufficient material";

    readonly YarchessBot _bot;
    readonly BotConfig _cfg;
    readonly Random _thinkRng;

    public GameState Game { get; }
    public List<MoveNote?> Notes { get; }
    public ChessClock Clock { get; }
    public TimeControl Control { get; }
    public bool HumanWhite { get; }
    public int Seed { get; }
    public int Depth => _cfg.Depth;
    public string? Result { get; private set; }
    public string? Termination { get; private set; }

    public bool IsOver => Result != null;
    public bool HumanTurn => Game.Board.WhiteToMove == HumanWhite;

    public GameSession(YarchessBot bot, BotConfig cfg, TimeControl tc, bool humanWhite, int seed, ChessClock clock,
        IReadOnlyList<string>? moves = null, IReadOnlyList<MoveNote?>? notes = null, long? whiteMs = null, long? blackMs = null)
    {
        _bot = bot; _cfg = cfg; _thinkRng = new Random(seed);
        Control = tc; HumanWhite = humanWhite; Seed = seed; Clock = clock;
        Game = GameState.FromMoves(moves ?? []);
        Notes = [.. (notes ?? []).Take(Game.Uci.Count)];
        while (Notes.Count < Game.Uci.Count) Notes.Add(null);
        if (whiteMs is long w && blackMs is long b) clock.Restore(tc, w, b, Game.Uci.Count, Game.Board.WhiteToMove);
        else clock.Reset(tc);
        UpdateStatus();
    }

    public void ApplyHuman(string uci)
    {
        if (IsOver || !HumanTurn) throw new InvalidOperationException("Not the human's turn");
        Apply(uci, null);
    }

    /// <summary>Lets the bot think (engine + human-like delay) and plays its move. False if the game ended meanwhile.</summary>
    public async Task<bool> PlayBotMoveAsync(Func<long, CancellationToken, Task> delay, CancellationToken ct)
    {
        if (IsOver || HumanTurn) return false;
        bool botWhite = !HumanWhite;
        long rem = Clock.Remaining(botWhite);
        var (timeFactor, depthBonus) = ThinkTime.Curve(_cfg.TimeCurve, Game.Board.FullmoveNumber, rem, Control.BaseMs, _cfg.RichTimeShare);
        int engineBudget = Control.Timed ? ThinkTime.EngineBudgetMs(Control.Id, rem, Control.IncSec) : (int)ThinkTime.UnlimitedEngineCapMs;
        double boost = Control.Timed ? ThinkTime.PressureBoost(rem) : 1;

        long started = Environment.TickCount64;
        var d = await _bot.ThinkAsync(Game.Board.Clone(), [.. Game.Uci], movetimeMs: engineBudget, ct: ct,
            blunderBoost: boost, depthBonus: depthBonus);
        long wait = ThinkTime.HumanMs(Control.Id, rem, Control.IncSec, d.Source == "book", timeFactor, _thinkRng)
                    - (Environment.TickCount64 - started);
        if (wait > 0) await delay(wait, ct);
        ct.ThrowIfCancellationRequested();
        if (IsOver) return false;

        Apply(d.Move, d.Source == "book" ? null : new MoveNote(d.Loss, d.Blunder));
        return true;
    }

    public bool CanTakeback => !IsOver && HumanTurn && Game.Uci.Count >= (HumanWhite ? 2 : 3);

    public void Takeback()
    {
        if (!CanTakeback) return;
        Game.Undo(2);
        Notes.RemoveRange(Game.Uci.Count, Notes.Count - Game.Uci.Count);
        Clock.RestartTurn(Game.Board.WhiteToMove);
    }

    public void Resign()
    {
        if (IsOver) return;
        Finish(HumanWhite ? "0-1" : "1-0", ResignTermination);
    }

    /// <summary>Ends the game if the side to move has run out of time. A flag against a lone king (or king + minor) is a draw.</summary>
    public bool CheckFlag()
    {
        if (IsOver || !Clock.IsFlagFallen) return false;
        bool loserWhite = Clock.WhiteToMove;
        Clock.SetFlagged(loserWhite);
        if (Game.Board.HasMatingMaterial(!loserWhite)) Finish(loserWhite ? "0-1" : "1-0", TimeTermination);
        else Finish("1/2-1/2", TimeVsInsufficientTermination);
        return true;
    }

    public double HumanScore => Result == null ? 0 : GameRunner.ScoreFor(Result, HumanWhite);
    public double? BotAcpl
    {
        get
        {
            var losses = Notes.OfType<MoveNote>().Select(n => n.Loss).ToList();
            return losses.Count == 0 ? null : losses.Average();
        }
    }
    public int BotBlunders => Notes.Count(n => n?.Blunder == true);

    void Apply(string uci, MoveNote? note)
    {
        Game.Apply(uci);
        Notes.Add(note);
        UpdateStatus();
        Clock.Press(Game.Uci.Count, IsOver);
    }

    void UpdateStatus()
    {
        if (IsOver) return;
        var (r, t) = Game.Status();
        if (r != null) Finish(r, t);
    }

    void Finish(string result, string termination)
    {
        Result = result;
        Termination = termination;
        Clock.Stop();
    }
}

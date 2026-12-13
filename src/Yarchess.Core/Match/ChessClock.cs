namespace Yarchess.Core.Match;

/// <summary>
/// Two-sided game clock. Starts after White's first move and adds the increment from each side's
/// second move on. Time comes from an injected source so it can be tested without waiting.
/// </summary>
public sealed class ChessClock(Func<long> nowMs)
{
    long _white, _black, _turnStart;

    public TimeControl Control { get; private set; } = TimeControl.Unlimited;
    public bool Running { get; private set; }
    public bool WhiteToMove { get; private set; } = true;

    public static ChessClock System() => new(() => Environment.TickCount64);

    public void Reset(TimeControl tc) => Restore(tc, tc.BaseMs, tc.BaseMs, plies: 0, whiteToMove: true);

    public void Restore(TimeControl tc, long whiteMs, long blackMs, int plies, bool whiteToMove)
    {
        Control = tc;
        _white = whiteMs; _black = blackMs;
        WhiteToMove = whiteToMove;
        Running = tc.Timed && plies >= 1;
        _turnStart = nowMs();
    }

    public long Remaining(bool white)
    {
        long ms = white ? _white : _black;
        if (Running && WhiteToMove == white) ms -= nowMs() - _turnStart;
        return Math.Max(0, ms);
    }

    public bool IsFlagFallen => Running && Remaining(WhiteToMove) == 0;

    /// <summary>The side to move has just moved: charge its time, add the increment, start the opponent's clock.</summary>
    public void Press(int pliesPlayed, bool gameOver)
    {
        bool mover = WhiteToMove;
        if (Control.Timed)
        {
            if (Running) Charge(mover);
            if (pliesPlayed >= 2) Add(mover, Control.IncMs);
        }
        WhiteToMove = !mover;
        Running = Control.Timed && pliesPlayed >= 1 && !gameOver;
        _turnStart = nowMs();
    }

    public void Stop()
    {
        if (Running) Charge(WhiteToMove);
        Running = false;
    }

    public void SetFlagged(bool white)
    {
        if (white) _white = 0; else _black = 0;
        Running = false;
    }

    /// <summary>After a takeback: same side to move again, its turn restarts now (time is not refunded).</summary>
    public void RestartTurn(bool whiteToMove)
    {
        WhiteToMove = whiteToMove;
        _turnStart = nowMs();
    }

    void Charge(bool white) => Add(white, -(nowMs() - _turnStart));
    void Add(bool white, long ms) { if (white) _white += ms; else _black += ms; }
}

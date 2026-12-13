using Yarchess.Core.Chess;
using Yarchess.Core.Engine;
using Yarchess.Core.Humanizer;

namespace Yarchess.Core.Match;

public interface IPlayer
{
    string Name { get; }
    Task NewGameAsync() => Task.CompletedTask;
    /// <summary>Returns a UCI move, or null to resign.</summary>
    Task<string?> GetMoveAsync(Board board, IReadOnlyList<string> history);
}


/// <param name="depthBonus">Extra search depth by full-move number (time curve without a clock).</param>
public sealed class BotPlayer(YarchessBot bot, string name = "Yarchess", Func<int, int>? depthBonus = null) : IPlayer
{
    public string Name => name;
    public List<Decision> Decisions { get; } = [];
    public Task NewGameAsync() { Decisions.Clear(); return bot.NewGameAsync(); }
    public async Task<string?> GetMoveAsync(Board board, IReadOnlyList<string> history)
    {
        var d = await bot.ThinkAsync(board, history, depthBonus: depthBonus?.Invoke(board.FullmoveNumber) ?? 0);
        Decisions.Add(d);
        return d.Move;
    }
}

public sealed class EnginePlayer(IMoveEngine engine, string name, int movetimeMs) : IPlayer
{
    public string Name => name;
    public Task NewGameAsync() { engine.NewGame(); return Task.CompletedTask; }
    public Task<string?> GetMoveAsync(Board board, IReadOnlyList<string> history) =>
        Task.FromResult<string?>(engine.BestMove(board.ToFen(), movetimeMs));
}

public sealed record GameRecord(string Result, string Termination, IReadOnlyList<string> Uci, IReadOnlyList<string> San);

/// <summary>A game in progress: moves, SAN, repetition tracking, end detection, takeback.</summary>
public sealed class GameState
{
    readonly Dictionary<string, int> _reps = new();
    public Board Board { get; private set; } = Board.Start();
    public List<string> Uci { get; } = [];
    public List<string> San { get; } = [];

    public GameState() => _reps[Board.PositionKey] = 1;

    public static GameState FromMoves(IEnumerable<string> uci)
    {
        var g = new GameState();
        foreach (var m in uci) g.Apply(m);
        return g;
    }

    public string Apply(string uci)
    {
        if (!Board.LegalMoves().Contains(uci)) throw new InvalidOperationException($"Illegal move {uci}");
        var s = Board.ToSan(uci);
        Board.MakeMove(uci);
        Uci.Add(uci); San.Add(s);
        _reps[Board.PositionKey] = _reps.GetValueOrDefault(Board.PositionKey) + 1;
        return s;
    }

    public void Undo(int plies)
    {
        var keep = Uci.Take(Math.Max(0, Uci.Count - plies)).ToList();
        Board = Board.Start(); Uci.Clear(); San.Clear(); _reps.Clear();
        _reps[Board.PositionKey] = 1;
        foreach (var m in keep) Apply(m);
    }

    public (string? Result, string Termination) Status() => GameRunner.Status(Board, _reps);
}

public static class GameRunner
{
    public static async Task<GameRecord> PlayAsync(IPlayer white, IPlayer black, Action<Board, string, string>? onMove = null, int maxPlies = 600)
    {
        await white.NewGameAsync(); await black.NewGameAsync();
        var g = new GameState();
        while (true)
        {
            var (res, term) = g.Status();
            if (res != null) return new(res, term, g.Uci, g.San);
            if (g.Uci.Count >= maxPlies) return new("1/2-1/2", "move limit", g.Uci, g.San);

            var p = g.Board.WhiteToMove ? white : black;
            var m = await p.GetMoveAsync(g.Board.Clone(), g.Uci);
            if (m == null) return new(g.Board.WhiteToMove ? "0-1" : "1-0", $"{p.Name} resigned", g.Uci, g.San);
            var s = g.Apply(m);
            onMove?.Invoke(g.Board, m, s);
        }
    }

    public static (string? Result, string Termination) Status(Board b, IReadOnlyDictionary<string, int> reps)
    {
        if (b.LegalMoves().Count == 0)
            return b.InCheck() ? (b.WhiteToMove ? "0-1" : "1-0", "checkmate") : ("1/2-1/2", "stalemate");
        if (b.HalfmoveClock >= 100) return ("1/2-1/2", "50-move rule");
        if (reps.GetValueOrDefault(b.PositionKey) >= 3) return ("1/2-1/2", "threefold repetition");
        if (b.IsInsufficientMaterial()) return ("1/2-1/2", "insufficient material");
        return (null, "");
    }

    public static double ScoreFor(string result, bool white) => result switch
    {
        "1-0" => white ? 1 : 0,
        "0-1" => white ? 0 : 1,
        _ => 0.5,
    };
}

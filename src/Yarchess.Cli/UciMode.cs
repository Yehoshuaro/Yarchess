using Yarchess.Core.Chess;
using Yarchess.Core.Engine;
using Yarchess.Core.Humanizer;

namespace Yarchess.Cli;

/// <summary>Minimal UCI protocol so the bot runs inside any free chess GUI.</summary>
public static class UciMode
{
    public static void Run(AppContextFactory ctx)
    {
        YarchessBot? bot = null;
        UciEngine? engine = null;
        int seed = ctx.Seed;
        var board = Board.Start();
        var history = new List<string>();
        bool fromStart = true;

        void Ensure()
        {
            if (bot != null) return;
            (bot, engine) = ctx.NewBot(seed);
        }

        string? line;
        while ((line = Console.ReadLine()) != null)
        {
            var t = line.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (t.Length == 0) continue;
            switch (t[0])
            {
                case "uci":
                    Console.WriteLine("id name Yarchess 1.0");
                    Console.WriteLine("id author Yarchess");
                    Console.WriteLine("option name Seed type spin default 0 min 0 max 2147483647");
                    Console.WriteLine("uciok");
                    break;
                case "setoption":
                    var name = Between(t, "name", "value");
                    var value = Between(t, "value", null);
                    if (name.Equals("Seed", StringComparison.OrdinalIgnoreCase) && int.TryParse(value, out var s) && s != 0) { seed = s; Reset(); }
                    break;
                case "isready": Ensure(); Console.WriteLine("readyok"); break;
                case "ucinewgame": Ensure(); bot!.NewGameAsync().GetAwaiter().GetResult(); break;
                case "position":
                    int mi = Array.IndexOf(t, "moves");
                    fromStart = t.Length > 1 && t[1] == "startpos";
                    board = fromStart ? Board.Start()
                        : Board.FromFen(string.Join(' ', t.Skip(2).Take((mi < 0 ? t.Length : mi) - 2)));
                    history = [];
                    if (mi > 0) foreach (var m in t.Skip(mi + 1)) { board.MakeMove(m); history.Add(m); }
                    break;
                case "go":
                    Ensure();
                    var d = bot!.ThinkAsync(board, history, fromStart).GetAwaiter().GetResult();
                    Console.WriteLine($"info string source {d.Source} target {d.TargetCpl:F0} loss {d.Loss}");
                    Console.WriteLine($"bestmove {d.Move}");
                    break;
                case "quit": engine?.Dispose(); return;
            }
            Console.Out.Flush();
        }
        engine?.Dispose();

        void Reset() { engine?.Dispose(); bot = null; engine = null; }
    }

    static string Between(string[] t, string from, string? to)
    {
        int a = Array.IndexOf(t, from);
        if (a < 0) return "";
        int b = to == null ? t.Length : Array.IndexOf(t, to);
        if (b < 0) b = t.Length;
        return string.Join(' ', t.Skip(a + 1).Take(b - a - 1));
    }
}

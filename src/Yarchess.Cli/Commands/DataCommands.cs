using Yarchess.Core.Calibration;
using Yarchess.Core.Chess;
using Yarchess.Core.Data;

namespace Yarchess.Cli.Commands;

internal static class DataCommands
{
    static IEnumerable<PgnGame> ReadPgns(AppContextFactory ctx, Args a)
    {
        var src = a.Get("pgn") ?? Path.Combine(ctx.DataDir, "raw");
        var files = Directory.Exists(src) ? Directory.GetFiles(src, "*.pgn") : [src];
        return files.SelectMany(f => Pgn.Parse(File.ReadAllText(f)));
    }

    public static void BuildBook(AppContextFactory ctx, Args a)
    {
        var games = ReadPgns(ctx, a).ToList();
        var book = OpeningBook.Build(games, ctx.Config.Players, ctx.Config.BookMaxPly);
        var path = Path.Combine(ctx.DataDir, "book.json");
        book.Save(path);
        Console.WriteLine($"{games.Count} партий -> {book.Positions} позиций в {path}");
    }

    public static void Stats(AppContextFactory ctx, Args a)
    {
        var names = new HashSet<string>(ctx.Config.Players, StringComparer.OrdinalIgnoreCase);
        var acc = new StyleAccumulator();
        int skipped = 0;
        foreach (var g in ReadPgns(ctx, a))
        {
            bool? white = names.Contains(g.Header("White")) ? true : names.Contains(g.Header("Black")) ? false : null;
            var uci = white == null ? null : g.ToUci();
            if (uci == null) { skipped++; continue; }
            acc.AddGame(uci, white!.Value);
        }
        var s = acc.Summary();
        Console.WriteLine($"""
            Партий: {s.Games} (пропущено {skipped}), твоих ходов: {s.Moves}
            шахов/100: {s.ChecksPer100:F1}  взятий/100: {s.CapturesPer100:F1}  вскрытых шахов/100: {s.DiscoveredChecksPer100:F2}
            ранний ферзь/партия: {s.EarlyQueenPerGame:F2}  длинная рокировка: {s.LongCastleShare:P0}
            сдвоений своих пешек/100: {s.DoubledPawnsPer100:F2}  жертв/партия (эвристика): {s.SacrificesPerGame:F2}  полуходов/партия: {s.AvgPlies:F0}
            """);
    }
}

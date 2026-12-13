using System.Globalization;
using Yarchess.Core.Calibration;
using Yarchess.Core.Chess;
using Yarchess.Core.Match;

namespace Yarchess.Cli.Commands;

internal static class CalibrateCommand
{
    public static async Task RunAsync(AppContextFactory ctx, Args a)
    {
        int games = a.Int("games", 10), elo = a.Int("elo", 1500), movetime = a.Int("movetime", 100);
        bool useJudge = a.Get("judge") != null;
        var cfg = ctx.BotConfig;
        var (bot, engine) = ctx.NewBot(ctx.Seed);
        using var _ = engine;
        using var sf = ctx.NewEngine();
        sf.LimitStrength(elo);
        using var judgeEngine = useJudge ? ctx.NewEngine() : null;
        var judge = judgeEngine == null ? null : new Judge(judgeEngine);

        // Without a clock the time curve can only add its base depth bonus.
        var player = new BotPlayer(bot, depthBonus: m => ThinkTime.Curve(cfg.TimeCurve, m, 0, 0, cfg.RichTimeShare).DepthBonus);
        string tc = ctx.TimeControl ?? "base";
        Console.WriteLine($"Контроль: {tc} | соперник: Stockfish UCI_Elo {elo}, {movetime} мс/ход | партий: {games}"
                          + (judge != null ? $" | судья: Stockfish, глубина {judge.Depth}" : ""));

        var r = await Calibrator.RunAsync(player, new EnginePlayer(sf, $"Stockfish {elo}", movetime), elo, games, judge,
            (i, rec) => Console.WriteLine($"  партия {i}: {rec.Result} ({rec.Termination}, {rec.Uci.Count} полуходов)"));
        SavePgn(ctx, r, elo, tc);

        var s = r.Style;
        Console.WriteLine($"\nСчёт бота: {r.Score}/{r.Games}");
        if (r.Judge is { } j)
        {
            Console.WriteLine($"""
                Ходов бота:            {j.Moves}
                ACPL:                  {j.Acpl:F1} ± {j.AcplStandardError:F1}
                Зевков на 100 ходов:   {j.BlundersPer100:F2}  (падение шанса ≥ {Judge.BlunderWinDrop} п.п.)
                Шахов на 100 ходов:    {s.ChecksPer100:F1}
                Доля длинных рокировок: {s.LongCastleShare:F2}
                """);
            var inv = CultureInfo.InvariantCulture;
            Console.WriteLine(string.Format(inv, "RESULT {0} elo={1} games={2} moves={3} acpl={4:F2} se={5:F2} blunders100={6:F2} checks100={7:F1} long={8:F2}",
                tc, elo, r.Games, j.Moves, j.Acpl, j.AcplStandardError, j.BlundersPer100, s.ChecksPer100, s.LongCastleShare));
        }
        else
        {
            Console.WriteLine($"Шахов на 100 ходов: {s.ChecksPer100:F1}, доля длинных рокировок: {s.LongCastleShare:F2}");
        }
    }

    static void SavePgn(AppContextFactory ctx, CalibrationReport r, int elo, string tc)
    {
        Directory.CreateDirectory(Path.Combine(ctx.Root, "games"));
        var path = Path.Combine(ctx.Root, "games", $"calibration-{tc}-{elo}-{DateTime.Now:yyyyMMdd-HHmmss}.pgn");
        for (int i = 0; i < r.Records.Count; i++)
        {
            var rec = r.Records[i];
            bool botWhite = i % 2 == 0;
            File.AppendAllText(path, Pgn.Write(new Dictionary<string, string>
            {
                ["Event"] = $"Yarchess calibration {tc}",
                ["Round"] = (i + 1).ToString(),
                ["White"] = botWhite ? "Yarchess" : $"Stockfish {elo}",
                ["Black"] = botWhite ? $"Stockfish {elo}" : "Yarchess",
                ["Result"] = rec.Result,
            }, rec.San, rec.Result));
        }
    }
}

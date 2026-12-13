using Yarchess.Core.Match;

namespace Yarchess.Core.Calibration;

public sealed record CalibrationReport(
    int Games, double Score, int OpponentElo,
    JudgeSummary? Judge, StyleSummary Style, IReadOnlyList<GameRecord> Records);

/// <summary>Plays the bot against a strength-limited engine; optionally scores every bot move with a <see cref="Judge"/>.</summary>
public static class Calibrator
{
    public static async Task<CalibrationReport> RunAsync(IPlayer bot, IPlayer opponent, int opponentElo, int games,
        Judge? judge = null, Action<int, GameRecord>? onGame = null)
    {
        double score = 0;
        var style = new StyleAccumulator();
        var judged = new JudgeAccumulator();
        var records = new List<GameRecord>();
        for (int g = 0; g < games; g++)
        {
            bool botWhite = g % 2 == 0;
            var rec = botWhite ? await GameRunner.PlayAsync(bot, opponent) : await GameRunner.PlayAsync(opponent, bot);
            records.Add(rec);
            score += GameRunner.ScoreFor(rec.Result, botWhite);
            style.AddGame(rec.Uci, botWhite);
            if (judge != null) judged.Add(await judge.ScoreGameAsync(rec.Uci, botWhite));
            onGame?.Invoke(g + 1, rec);
        }
        return new(games, score, opponentElo,
            judge == null ? null : judged.Summary(), style.Summary(), records);
    }

}

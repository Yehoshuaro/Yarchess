using System.Globalization;
using System.Text;
using Yarchess.Core.Match;

namespace Yarchess.Web.Services;

/// <summary>PGN, CSV report and Russian labels for finished games.</summary>
public static class GameExport
{
    public static string TerminationText(string? t) => t switch
    {
        "checkmate" => "мат",
        "stalemate" => "пат",
        "threefold repetition" => "троекратное повторение",
        "50-move rule" => "правило 50 ходов",
        "insufficient material" => "недостаточно материала",
        GameSession.ResignTermination => "сдался",
        GameSession.TimeTermination => "время",
        GameSession.TimeVsInsufficientTermination => "время, у соперника мало материала",
        null => "",
        _ => t,
    };

    public static string Pgn(GameSession s, int round, string result, string termination) => Core.Chess.Pgn.Write(new Dictionary<string, string>
    {
        ["Event"] = $"Yarchess, {s.Control.Label.ToLowerInvariant()}",
        ["Site"] = "Yarchess",
        ["Date"] = DateTime.Now.ToString("yyyy.MM.dd", CultureInfo.InvariantCulture),
        ["Round"] = round.ToString(CultureInfo.InvariantCulture),
        ["White"] = s.HumanWhite ? "Player" : "Yarchess",
        ["Black"] = s.HumanWhite ? "Yarchess" : "Player",
        ["Result"] = result,
        ["TimeControl"] = s.Control.PgnTag,
        ["Termination"] = termination,
        ["Annotator"] = $"Yarchess, depth {s.Depth}, seed {s.Seed}",
    }, s.Game.San, result);

    public static SavedGame ToSaved(GameSession s, int number) => new(
        number, DateTime.Now.ToString("dd.MM.yy HH:mm", CultureInfo.InvariantCulture), s.HumanWhite, s.Result!,
        TerminationText(s.Termination), s.Game.San.Count, string.Join(' ', s.Game.San.Take(6)), "prime", s.Depth, s.Seed,
        Math.Round(s.BotAcpl ?? 0, 1), s.BotBlunders, Pgn(s, number, s.Result!, TerminationText(s.Termination)), s.Control.Id);

    public static string Csv(IReadOnlyList<SavedGame> history)
    {
        static string Q(string v) => v.Contains(',') || v.Contains('"') ? $"\"{v.Replace("\"", "\"\"")}\"" : v;
        var inv = CultureInfo.InvariantCulture;
        var sb = new StringBuilder("number,date,time_control,my_color,result,my_score,termination,moves,opening,bot_acpl,bot_blunders,seed\n");
        foreach (var g in history)
            sb.AppendLine(string.Join(',', g.Number, Q(g.Date), TimeControlShort(g), g.HumanWhite ? "white" : "black", g.Result,
                g.MyScore.ToString(inv), Q(g.Termination), (g.Plies + 1) / 2, Q(g.Opening), g.BotAcpl.ToString(inv), g.BotBlunders, g.Seed));
        sb.AppendLine($"TOTAL,,,,,{history.Sum(g => g.MyScore).ToString(inv)}/{history.Count},,,,,,");
        return sb.ToString();
    }

    public static string TimeControlShort(SavedGame g) =>
        string.IsNullOrEmpty(g.TimeControl) ? "—" : TimeControl.Get(g.TimeControl).Short;

    public static string Plural(int n, string one, string few, string many) =>
        (n % 10 == 1 && n % 100 != 11) ? one : (n % 10 is >= 2 and <= 4 && (n % 100 < 12 || n % 100 > 14)) ? few : many;

    public static string FormatClock(long ms)
    {
        var t = TimeSpan.FromMilliseconds(ms);
        return ms < 20_000 ? $"{(int)t.TotalSeconds}.{t.Milliseconds / 100}" : $"{(int)t.TotalMinutes}:{t.Seconds:00}";
    }
}

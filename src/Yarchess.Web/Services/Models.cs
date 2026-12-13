using System.Text.Json;
using System.Text.Json.Serialization;
using Yarchess.Core.Match;

namespace Yarchess.Web.Services;

/// <summary>A finished game kept in localStorage. Level/Depth stay for records saved by older versions.</summary>
public sealed record SavedGame(
    int Number, string Date, bool HumanWhite, string Result, string Termination, int Plies,
    string Opening, string Level, int Depth, int Seed, double BotAcpl, int BotBlunders, string Pgn, string TimeControl = "")
{
    public double MyScore => GameRunner.ScoreFor(Result, HumanWhite);
}

/// <summary>The game in progress, restored after a page reload.</summary>
public sealed record CurrentGame(bool HumanWhite, int Seed, string TimeControl, List<string> Uci, List<MoveNote?> Notes,
    long WhiteMs, long BlackMs);

/// <summary>Board state handed to chessground.</summary>
public sealed record BoardState(string Fen, string Orientation, string TurnColor, string MovableColor,
    Dictionary<string, List<string>> Dests, string[]? LastMove, bool Check, bool PlayPremove);

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(List<SavedGame>))]
[JsonSerializable(typeof(CurrentGame))]
[JsonSerializable(typeof(BoardState))]
internal sealed partial class WebJsonContext : JsonSerializerContext;

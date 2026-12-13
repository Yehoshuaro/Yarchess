using Yarchess.Core.Chess;
using Yarchess.Core.Humanizer;

namespace Yarchess.Core.Calibration;

public sealed record StyleSummary(
    int Games, int Moves, double ChecksPer100, double CapturesPer100, double DiscoveredChecksPer100,
    double EarlyQueenPerGame, double LongCastleShare, double DoubledPawnsPer100, double SacrificesPerGame, double AvgPlies);

/// <summary>Counts style markers over the player's own moves.</summary>
public sealed class StyleAccumulator
{
    int _games, _moves, _checks, _captures, _disc, _earlyQueen, _long, _short, _doubled, _sacs, _plies;

    public void AddGame(IReadOnlyList<string> uci, bool playerIsWhite)
    {
        _games++; _plies += uci.Count;
        var b = Board.Start();
        bool castled = false;
        for (int i = 0; i < uci.Count; i++)
        {
            if (b.WhiteToMove == playerIsWhite)
            {
                var f = MoveFeatures.Analyze(b, uci[i]);
                _moves++;
                if (f.Check) _checks++;
                if (f.Capture) _captures++;
                if (f.DiscoveredCheck) _disc++;
                if (f.QueenMove && i < MoveSelector.EarlyQueenPlies) _earlyQueen++;
                if (f.CreatesDoubledPawn) _doubled++;
                if (f.Sacrifice) _sacs++;
                if (!castled && f.LongCastle) { _long++; castled = true; }
                if (!castled && f.ShortCastle) { _short++; castled = true; }
            }
            b.MakeMove(uci[i]);
        }
    }

    public StyleSummary Summary()
    {
        double per100(int x) => _moves == 0 ? 0 : 100.0 * x / _moves;
        double perGame(int x) => _games == 0 ? 0 : (double)x / _games;
        return new(_games, _moves, per100(_checks), per100(_captures), per100(_disc), perGame(_earlyQueen),
            _long + _short == 0 ? 0 : (double)_long / (_long + _short), per100(_doubled), perGame(_sacs), perGame(_plies));
    }
}

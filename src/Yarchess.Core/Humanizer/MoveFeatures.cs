using Yarchess.Core.Chess;

namespace Yarchess.Core.Humanizer;

public sealed record MoveFeatures(
    bool Check, bool Capture, bool DiscoveredCheck, bool LongCastle, bool ShortCastle,
    bool QueenMove, bool CreatesDoubledPawn, bool Sacrifice, bool NearEnemyKing,
    int KingZoneAttackDelta = 0, bool PawnStorm = false, bool Retreat = false, bool QueenPromotion = false)
{
    const int NearKingDistance = 2;
    /// <summary>A pawn push counts as a storm from the 4th rank (0-based 3) towards the enemy king.</summary>
    const int StormMinRank = 3;

    public static MoveFeatures Analyze(Board b, string uci)
    {
        bool w = b.WhiteToMove;
        int from = Board.Sq(uci[..2]), to = Board.Sq(uci[2..4]);
        char p = b[from], cap = b[to], pl = char.ToLowerInvariant(p);
        bool castle = pl == 'k' && Math.Abs(to - from) == 2;
        bool capture = cap != '\0' || (pl == 'p' && from % 8 != to % 8);

        var a = b.Clone();
        a.MakeMove(uci);
        int enemyKing = a.KingSquare(!w);
        bool check = a.InCheck();
        bool disc = check && !castle && a.Attackers(enemyKing, w).Any(s => s != to);

        bool sac = false;
        if (!castle && pl != 'k')
        {
            var att = a.Attackers(to, !w);
            if (att.Count > 0)
            {
                int mv = Board.Value(p), cv = cap != '\0' ? Board.Value(cap) : capture ? 1 : 0;
                int minAtt = att.Min(s => Board.Value(a[s]));
                bool defended = a.Attackers(to, w).Count > 0;
                sac = mv - cv >= 2 && (minAtt < mv || !defended);
            }
        }
        bool near = enemyKing >= 0 && Math.Max(Math.Abs(enemyKing % 8 - to % 8), Math.Abs(enemyKing / 8 - to / 8)) <= NearKingDistance;

        int ekBefore = b.KingSquare(!w);
        int zoneDelta = ekBefore >= 0 ? ZoneAttacks(a, ekBefore, w) - ZoneAttacks(b, ekBefore, w) : 0;
        int fwd(int s) => w ? s / 8 : 7 - s / 8;
        bool storm = pl == 'p' && ekBefore >= 0 && Math.Abs(to % 8 - ekBefore % 8) <= 1 && fwd(to) >= StormMinRank;
        bool retreat = !capture && !castle && pl != 'k' && pl != 'p' && fwd(to) < fwd(from)
                       && !b.IsAttacked(from, !w) && !b.InCheck();

        return new MoveFeatures(check, capture, disc, castle && to < from, castle && to > from,
            pl == 'q', DoubledFiles(a, w) > DoubledFiles(b, w), sac, near, zoneDelta, storm, retreat, uci.Length == 5 && uci[4] == 'q');
    }

    /// <summary>Number of attacks by <paramref name="white"/> on the 3x3 zone around a king square.</summary>
    public static int ZoneAttacks(Board b, int king, bool white)
    {
        int n = 0, kf = king % 8, kr = king / 8;
        for (int df = -1; df <= 1; df++)
            for (int dr = -1; dr <= 1; dr++)
            {
                int f = kf + df, r = kr + dr;
                if (f is >= 0 and < 8 && r is >= 0 and < 8) n += b.Attackers(r * 8 + f, white).Count;
            }
        return n;
    }

    public static int DoubledFiles(Board b, bool white)
    {
        char pawn = white ? 'P' : 'p';
        int extra = 0;
        for (int f = 0; f < 8; f++)
        {
            int n = 0;
            for (int r = 0; r < 8; r++) if (b[r * 8 + f] == pawn) n++;
            if (n > 1) extra += n - 1;
        }
        return extra;
    }
}

using System.Text;

namespace Yarchess.Core.Chess;

public enum Phase { Opening, Middlegame, Endgame }

/// <summary>Mailbox board (a1 = 0, h8 = 63) with full legal move generation, SAN and FEN.</summary>
public sealed partial class Board
{
    public const string StartFen = "rnbqkbnr/pppppppp/8/8/8/8/PPPPPPPP/RNBQKBNR w KQkq - 0 1";

    static readonly (int F, int R)[] KnightD = [(1, 2), (2, 1), (2, -1), (1, -2), (-1, -2), (-2, -1), (-2, 1), (-1, 2)];
    static readonly (int F, int R)[] KingD = [(1, 0), (1, 1), (0, 1), (-1, 1), (-1, 0), (-1, -1), (0, -1), (1, -1)];
    static readonly (int F, int R)[] RookD = [(1, 0), (-1, 0), (0, 1), (0, -1)];
    static readonly (int F, int R)[] BishopD = [(1, 1), (1, -1), (-1, 1), (-1, -1)];

    char[] _sq = new char[64];
    int _castle; // 1=K 2=Q 4=k 8=q

    public bool WhiteToMove { get; private set; } = true;
    public int EpSquare { get; private set; } = -1;
    public int HalfmoveClock { get; private set; }
    public int FullmoveNumber { get; private set; } = 1;

    public char this[int square] => _sq[square];

    public static Board Start() => FromFen(StartFen);
    public static int Sq(string s) => (s[1] - '1') * 8 + (s[0] - 'a');
    public static string Name(int s) => $"{(char)('a' + s % 8)}{(char)('1' + s / 8)}";
    public static int Value(char p) => char.ToLowerInvariant(p) switch
    { 'p' => 1, 'n' => 3, 'b' => 3, 'r' => 5, 'q' => 9, 'k' => 100, _ => 0 };
    static bool Own(char p, bool white) => p != '\0' && char.IsUpper(p) == white;

    public Board Clone()
    {
        var b = (Board)MemberwiseClone();
        b._sq = (char[])_sq.Clone();
        return b;
    }

    public static Board FromFen(string fen)
    {
        var p = fen.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var b = new Board();
        int r = 7, f = 0;
        foreach (var ch in p[0])
        {
            if (ch == '/') { r--; f = 0; }
            else if (char.IsDigit(ch)) f += ch - '0';
            else b._sq[r * 8 + f++] = ch;
        }
        b.WhiteToMove = p.Length < 2 || p[1] == "w";
        if (p.Length > 2)
            foreach (var c in p[2]) b._castle |= c switch { 'K' => 1, 'Q' => 2, 'k' => 4, 'q' => 8, _ => 0 };
        b.EpSquare = p.Length > 3 && p[3] != "-" ? Sq(p[3]) : -1;
        b.HalfmoveClock = p.Length > 4 ? int.Parse(p[4]) : 0;
        b.FullmoveNumber = p.Length > 5 ? int.Parse(p[5]) : 1;
        return b;
    }

    public string ToFen()
    {
        var sb = new StringBuilder();
        for (int r = 7; r >= 0; r--)
        {
            int empty = 0;
            for (int f = 0; f < 8; f++)
            {
                char c = _sq[r * 8 + f];
                if (c == '\0') { empty++; continue; }
                if (empty > 0) { sb.Append(empty); empty = 0; }
                sb.Append(c);
            }
            if (empty > 0) sb.Append(empty);
            if (r > 0) sb.Append('/');
        }
        string cs = (_castle & 1) != 0 ? "K" : "";
        cs += (_castle & 2) != 0 ? "Q" : "";
        cs += (_castle & 4) != 0 ? "k" : "";
        cs += (_castle & 8) != 0 ? "q" : "";
        return $"{sb} {(WhiteToMove ? 'w' : 'b')} {(cs == "" ? "-" : cs)} {(EpSquare < 0 ? "-" : Name(EpSquare))} {HalfmoveClock} {FullmoveNumber}";
    }

    /// <summary>Placement + side + castling + ep (only when an ep capture is possible): key for threefold repetition.</summary>
    public string PositionKey
    {
        get
        {
            var p = ToFen().Split(' ');
            bool epMatters = EpSquare >= 0 && LegalMoves().Any(m => Sq(m[2..4]) == EpSquare && char.ToLowerInvariant(_sq[Sq(m[..2])]) == 'p');
            return $"{p[0]} {p[1]} {p[2]} {(epMatters ? p[3] : "-")}";
        }
    }

    public int KingSquare(bool white) => Array.IndexOf(_sq, white ? 'K' : 'k');

    /// <summary>Squares of pieces of colour <paramref name="byWhite"/> attacking square s.</summary>
    public List<int> Attackers(int s, bool byWhite)
    {
        var res = new List<int>();
        int f = s % 8, r = s / 8;
        char P = byWhite ? 'P' : 'p', N = byWhite ? 'N' : 'n', B = byWhite ? 'B' : 'b',
             R = byWhite ? 'R' : 'r', Q = byWhite ? 'Q' : 'q', K = byWhite ? 'K' : 'k';
        int pr = byWhite ? r - 1 : r + 1;
        Add(f - 1, pr, P); Add(f + 1, pr, P);
        foreach (var d in KnightD) Add(f + d.F, r + d.R, N);
        foreach (var d in KingD) Add(f + d.F, r + d.R, K);
        Slide(RookD, R); Slide(BishopD, B);
        return res;

        void Add(int ff, int rr, char want)
        {
            if (ff is >= 0 and < 8 && rr is >= 0 and < 8 && _sq[rr * 8 + ff] == want) res.Add(rr * 8 + ff);
        }
        void Slide((int F, int R)[] dirs, char piece)
        {
            foreach (var d in dirs)
                for (int ff = f + d.F, rr = r + d.R; ff is >= 0 and < 8 && rr is >= 0 and < 8; ff += d.F, rr += d.R)
                {
                    char c = _sq[rr * 8 + ff];
                    if (c == '\0') continue;
                    if (c == piece || c == Q) res.Add(rr * 8 + ff);
                    break;
                }
        }
    }

    public bool IsAttacked(int s, bool byWhite) => Attackers(s, byWhite).Count > 0;
    public bool InCheck(bool white) { int k = KingSquare(white); return k >= 0 && IsAttacked(k, !white); }
    public bool InCheck() => InCheck(WhiteToMove);

    public List<string> LegalMoves()
    {
        var res = new List<string>();
        foreach (var m in PseudoMoves())
        {
            var b = Clone();
            b.MakeMove(m);
            if (!b.InCheck(WhiteToMove)) res.Add(m);
        }
        return res;
    }

    List<string> PseudoMoves()
    {
        var res = new List<string>();
        bool w = WhiteToMove;
        for (int s = 0; s < 64; s++)
        {
            char p = _sq[s];
            if (!Own(p, w)) continue;
            int f = s % 8, r = s / 8;
            switch (char.ToLowerInvariant(p))
            {
                case 'p':
                    int dir = w ? 8 : -8, startRank = w ? 1 : 6, lastRank = w ? 7 : 0, one = s + dir;
                    if (_sq[one] == '\0')
                    {
                        AddPawn(s, one);
                        if (r == startRank && _sq[one + dir] == '\0') res.Add(Uci(s, one + dir));
                    }
                    foreach (int df in (int[])[-1, 1])
                    {
                        if (f + df is < 0 or > 7) continue;
                        int t = one + df;
                        if (Own(_sq[t], !w) || t == EpSquare) AddPawn(s, t);
                    }
                    void AddPawn(int from, int to)
                    {
                        if (to / 8 == lastRank) foreach (var pr in "qrbn") res.Add(Uci(from, to) + pr);
                        else res.Add(Uci(from, to));
                    }
                    break;
                case 'n': Steps(KnightD); break;
                case 'k': Steps(KingD); break;
                case 'b': Slides(BishopD); break;
                case 'r': Slides(RookD); break;
                case 'q': Slides(BishopD); Slides(RookD); break;
            }

            void Steps((int F, int R)[] ds)
            {
                foreach (var d in ds)
                {
                    int ff = f + d.F, rr = r + d.R;
                    if (ff is < 0 or > 7 || rr is < 0 or > 7) continue;
                    int t = rr * 8 + ff;
                    if (!Own(_sq[t], w)) res.Add(Uci(s, t));
                }
            }
            void Slides((int F, int R)[] ds)
            {
                foreach (var d in ds)
                    for (int ff = f + d.F, rr = r + d.R; ff is >= 0 and < 8 && rr is >= 0 and < 8; ff += d.F, rr += d.R)
                    {
                        int t = rr * 8 + ff;
                        if (Own(_sq[t], w)) break;
                        res.Add(Uci(s, t));
                        if (_sq[t] != '\0') break;
                    }
            }
        }

        int k = w ? 4 : 60;
        char K = w ? 'K' : 'k', R = w ? 'R' : 'r';
        bool kBit = (_castle & (w ? 1 : 4)) != 0, qBit = (_castle & (w ? 2 : 8)) != 0;
        if (_sq[k] == K && (kBit || qBit) && !IsAttacked(k, !w))
        {
            if (kBit && _sq[k + 3] == R && _sq[k + 1] == '\0' && _sq[k + 2] == '\0'
                && !IsAttacked(k + 1, !w) && !IsAttacked(k + 2, !w)) res.Add(Uci(k, k + 2));
            if (qBit && _sq[k - 4] == R && _sq[k - 1] == '\0' && _sq[k - 2] == '\0' && _sq[k - 3] == '\0'
                && !IsAttacked(k - 1, !w) && !IsAttacked(k - 2, !w)) res.Add(Uci(k, k - 2));
        }
        return res;
    }

    static string Uci(int from, int to) => Name(from) + Name(to);

    /// <summary>Applies a move in UCI notation without legality checks.</summary>
    public void MakeMove(string uci)
    {
        int from = Sq(uci[..2]), to = Sq(uci[2..4]);
        char p = _sq[from], cap = _sq[to];
        bool w = WhiteToMove, pawn = char.ToLowerInvariant(p) == 'p';
        if (pawn && to == EpSquare && cap == '\0' && from % 8 != to % 8)
        {
            int capSq = to + (w ? -8 : 8);
            cap = _sq[capSq];
            _sq[capSq] = '\0';
        }
        _sq[to] = uci.Length == 5 ? (w ? char.ToUpperInvariant(uci[4]) : char.ToLowerInvariant(uci[4])) : p;
        _sq[from] = '\0';
        if (char.ToLowerInvariant(p) == 'k' && Math.Abs(to - from) == 2)
        {
            int rf = to > from ? from + 3 : from - 4, rt = to > from ? from + 1 : from - 1;
            _sq[rt] = _sq[rf];
            _sq[rf] = '\0';
        }
        if (p == 'K') _castle &= ~3;
        if (p == 'k') _castle &= ~12;
        foreach (int s in (int[])[from, to])
            _castle &= s switch { 0 => ~2, 7 => ~1, 56 => ~8, 63 => ~4, _ => ~0 };
        EpSquare = pawn && Math.Abs(to - from) == 16 ? (from + to) / 2 : -1;
        HalfmoveClock = pawn || cap != '\0' ? 0 : HalfmoveClock + 1;
        if (!w) FullmoveNumber++;
        WhiteToMove = !w;
    }

    public int NonPawnMaterial()
    {
        int sum = 0;
        foreach (var c in _sq) if (c != '\0' && "nbrqNBRQ".Contains(c)) sum += Value(c);
        return sum;
    }

    public Phase GetPhase(int openingFullmoves, int endgameMaterial) =>
        FullmoveNumber <= openingFullmoves ? Phase.Opening
        : NonPawnMaterial() <= endgameMaterial ? Phase.Endgame : Phase.Middlegame;

    public bool IsInsufficientMaterial() => !HasMatingMaterial(true) && !HasMatingMaterial(false) && TotalMinorsAtMostOne();

    /// <summary>False when the side has only a king or a king and one minor piece (relevant for a flag fall).</summary>
    public bool HasMatingMaterial(bool white)
    {
        var pieces = _sq.Where(c => Own(c, white) && char.ToLowerInvariant(c) != 'k').ToList();
        return !(pieces.Count == 0 || (pieces.Count == 1 && "nbNB".Contains(pieces[0])));
    }

    bool TotalMinorsAtMostOne() => _sq.Count(c => c != '\0' && char.ToLowerInvariant(c) != 'k') <= 1;
}

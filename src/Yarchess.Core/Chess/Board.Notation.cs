using System.Text;

namespace Yarchess.Core.Chess;

/// <summary>SAN conversion and a text diagram for the console.</summary>
public sealed partial class Board
{
    public string ToSan(string uci)
    {
        int from = Sq(uci[..2]), to = Sq(uci[2..4]);
        char p = _sq[from], pl = char.ToUpperInvariant(p);
        string san;
        if (pl == 'K' && Math.Abs(to - from) == 2) san = to > from ? "O-O" : "O-O-O";
        else
        {
            bool capture = _sq[to] != '\0' || (pl == 'P' && from % 8 != to % 8);
            if (pl == 'P')
                san = (capture ? $"{Name(from)[0]}x" : "") + Name(to) + (uci.Length == 5 ? "=" + char.ToUpperInvariant(uci[4]) : "");
            else
            {
                var others = LegalMoves()
                    .Where(m => m != uci && m[2..4] == uci[2..4] && _sq[Sq(m[..2])] == p)
                    .Select(m => Sq(m[..2])).ToList();
                string dis = "";
                if (others.Count > 0)
                {
                    bool sameFile = others.Any(o => o % 8 == from % 8), sameRank = others.Any(o => o / 8 == from / 8);
                    dis = !sameFile ? Name(from)[..1] : !sameRank ? Name(from)[1..] : Name(from);
                }
                san = pl + dis + (capture ? "x" : "") + Name(to);
            }
        }
        var b = Clone();
        b.MakeMove(uci);
        if (b.InCheck()) san += b.LegalMoves().Count == 0 ? "#" : "+";
        return san;
    }

    static string CleanSan(string s) =>
        s.Replace("0-0-0", "O-O-O").Replace("0-0", "O-O").Replace("e.p.", "").TrimEnd('+', '#', '!', '?').Trim();

    /// <summary>Parses SAN ("Nf3", "exd5", "O-O") or UCI ("g1f3"); returns UCI or null if illegal.</summary>
    public string? ParseMove(string text)
    {
        var legal = LegalMoves();
        var lower = text.Trim().ToLowerInvariant();
        if (legal.Contains(lower)) return lower;
        var clean = CleanSan(text);
        if (clean.Length >= 3 && clean[^2] != '=' && "QRBN".Contains(clean[^1]) && char.IsDigit(clean[^2]))
            clean = clean[..^1] + "=" + clean[^1]; // e8Q -> e8=Q
        foreach (var m in legal)
            if (CleanSan(ToSan(m)) == clean) return m;
        return null;
    }

    public string Ascii(bool whiteBottom = true)
    {
        var sb = new StringBuilder();
        for (int i = 0; i < 8; i++)
        {
            int r = whiteBottom ? 7 - i : i;
            sb.Append(r + 1).Append("  ");
            for (int j = 0; j < 8; j++)
            {
                int f = whiteBottom ? j : 7 - j;
                char c = _sq[r * 8 + f];
                sb.Append(c == '\0' ? ((r + f) % 2 == 0 ? '.' : ' ') : c).Append(' ');
            }
            sb.AppendLine();
        }
        sb.Append("   ").AppendLine(whiteBottom ? "a b c d e f g h" : "h g f e d c b a");
        return sb.ToString();
    }
}

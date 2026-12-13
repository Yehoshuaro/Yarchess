using System.Text;
using System.Text.RegularExpressions;

namespace Yarchess.Core.Chess;

public sealed record PgnGame(IReadOnlyDictionary<string, string> Headers, IReadOnlyList<string> San)
{
    public string Header(string key) => Headers.TryGetValue(key, out var v) ? v : "";
    public bool FromStartPosition => !Headers.ContainsKey("FEN");

    /// <summary>Replays SAN from the start position. Returns null if a move cannot be parsed.</summary>
    public List<string>? ToUci()
    {
        if (!FromStartPosition) return null;
        var b = Board.Start();
        var res = new List<string>(San.Count);
        foreach (var s in San)
        {
            var m = b.ParseMove(s);
            if (m == null) return null;
            b.MakeMove(m);
            res.Add(m);
        }
        return res;
    }
}

public static partial class Pgn
{
    [GeneratedRegex(@"^\[(\w+)\s+""(.*)""\]\s*$")] private static partial Regex HeaderRx();
    [GeneratedRegex(@"\{[^}]*\}")] private static partial Regex CommentRx();
    [GeneratedRegex(@"\([^()]*\)")] private static partial Regex VariationRx();
    [GeneratedRegex(@"\$\d+")] private static partial Regex NagRx();
    [GeneratedRegex(@"^\d+\.+")] private static partial Regex MoveNumberRx();

    static readonly HashSet<string> Results = ["1-0", "0-1", "1/2-1/2", "*"];

    public static List<PgnGame> Parse(string text)
    {
        var games = new List<PgnGame>();
        var headers = new Dictionary<string, string>();
        var body = new StringBuilder();

        void Flush()
        {
            var moves = Tokens(body.ToString());
            if (headers.Count > 0 || moves.Count > 0) games.Add(new PgnGame(headers, moves));
            headers = new Dictionary<string, string>();
            body.Clear();
        }

        foreach (var raw in text.Split('\n'))
        {
            var line = raw.Trim();
            var m = HeaderRx().Match(line);
            if (m.Success)
            {
                if (body.ToString().Trim().Length > 0) Flush();
                headers[m.Groups[1].Value] = m.Groups[2].Value;
            }
            else body.Append(line).Append(' ');
        }
        Flush();
        return games;
    }

    public static List<string> Tokens(string movetext)
    {
        var t = CommentRx().Replace(movetext, " ");
        while (VariationRx().IsMatch(t)) t = VariationRx().Replace(t, " ");
        t = NagRx().Replace(t, " ");
        var res = new List<string>();
        foreach (var tok in t.Split((char[])[' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            var x = MoveNumberRx().Replace(tok, "");
            if (x.Length == 0 || Results.Contains(x)) continue;
            res.Add(x);
        }
        return res;
    }

    public static string Write(IEnumerable<KeyValuePair<string, string>> headers, IReadOnlyList<string> san, string result,
        IReadOnlyList<string?>? comments = null)
    {
        var sb = new StringBuilder();
        foreach (var (k, v) in headers) sb.AppendLine($"[{k} \"{v}\"]");
        sb.AppendLine();
        var line = new StringBuilder();
        for (int i = 0; i < san.Count; i++)
        {
            var c = comments != null && i < comments.Count ? comments[i] : null;
            var tok = (i % 2 == 0 ? $"{i / 2 + 1}. " : "") + san[i] + (string.IsNullOrEmpty(c) ? "" : $" {{{c}}}");
            if (line.Length + tok.Length > 78) { sb.AppendLine(line.ToString().TrimEnd()); line.Clear(); }
            line.Append(tok).Append(' ');
        }
        line.Append(result);
        sb.AppendLine(line.ToString()).AppendLine();
        return sb.ToString();
    }
}

using System.Text.Json;
using Yarchess.Core.Chess;

namespace Yarchess.Core.Data;

/// <summary>Move frequencies keyed by the UCI move sequence from the start position, per colour.</summary>
public sealed class OpeningBook
{
    readonly Dictionary<string, Dictionary<string, double>> _w = new(), _b = new();

    public int MaxPly { get; init; } = 20;
    public double Exponent { get; init; } = 0.8;
    public int Positions => _w.Count + _b.Count;

    public static string Key(IEnumerable<string> history) => string.Join(' ', history);

    public void Add(bool white, string key, string move, double weight)
    {
        var d = white ? _w : _b;
        if (!d.TryGetValue(key, out var e)) d[key] = e = new Dictionary<string, double>();
        e[move] = e.GetValueOrDefault(move) + weight;
    }

    public IReadOnlyDictionary<string, double>? Entries(bool white, string key) =>
        (white ? _w : _b).TryGetValue(key, out var e) ? e : null;

    public void Merge(OpeningBook other)
    {
        foreach (var (white, src) in new[] { (true, other._w), (false, other._b) })
            foreach (var (k, moves) in src)
                foreach (var (m, wgt) in moves) Add(white, k, m, wgt);
    }

    /// <summary>Weighted random book move, or null when out of book.</summary>
    public string? Pick(bool white, IReadOnlyList<string> history, Random rng)
    {
        if (history.Count >= MaxPly) return null;
        var e = Entries(white, Key(history));
        if (e == null || e.Count == 0) return null;
        var items = e.OrderBy(kv => kv.Key, StringComparer.Ordinal).ToList();
        double total = items.Sum(kv => Math.Pow(kv.Value, Exponent)), x = rng.NextDouble() * total;
        foreach (var (m, wgt) in items)
        {
            x -= Math.Pow(wgt, Exponent);
            if (x <= 0) return m;
        }
        return items[^1].Key;
    }

    public static OpeningBook FromDictionary(Dictionary<string, Dictionary<string, Dictionary<string, double>>> data, int maxPly = 20, double exponent = 0.8)
    {
        var book = new OpeningBook { MaxPly = maxPly, Exponent = exponent };
        foreach (var (side, positions) in data)
            foreach (var (key, moves) in positions)
                foreach (var (m, wgt) in moves) book.Add(side == "w", key, m, wgt);
        return book;
    }

    public void Save(string path)
    {
        var data = new Dictionary<string, Dictionary<string, Dictionary<string, double>>> { ["w"] = _w, ["b"] = _b };
        File.WriteAllText(path, JsonSerializer.Serialize(data, ProfileJsonContext.Default.DictionaryStringDictionaryStringDictionaryStringDouble));
    }

    public static OpeningBook Load(string path, int maxPly = 20, double exponent = 0.8) => Parse(File.ReadAllText(path), maxPly, exponent);
    public static OpeningBook Parse(string json, int maxPly = 20, double exponent = 0.8) =>
        FromDictionary(JsonSerializer.Deserialize(json, ProfileJsonContext.Default.DictionaryStringDictionaryStringDictionaryStringDouble)!, maxPly, exponent);

    /// <summary>Builds a book from the player's own moves; wins weigh more than losses.</summary>
    public static OpeningBook Build(IEnumerable<PgnGame> games, ICollection<string> players, int maxPly = 20)
    {
        var book = new OpeningBook { MaxPly = maxPly };
        var names = new HashSet<string>(players, StringComparer.OrdinalIgnoreCase);
        foreach (var g in games)
        {
            bool? meWhite = names.Contains(g.Header("White")) ? true : names.Contains(g.Header("Black")) ? false : null;
            if (meWhite == null || !g.FromStartPosition) continue;
            var res = g.Header("Result");
            double wgt = res == "1/2-1/2" ? 1.0 : (res == "1-0") == meWhite ? 1.5 : 0.7;
            var b = Board.Start();
            var hist = new List<string>();
            foreach (var san in g.San.Take(maxPly))
            {
                var m = b.ParseMove(san);
                if (m == null) break;
                if (b.WhiteToMove == meWhite) book.Add(meWhite.Value, Key(hist), m, wgt);
                b.MakeMove(m);
                hist.Add(m);
            }
        }
        return book;
    }
}

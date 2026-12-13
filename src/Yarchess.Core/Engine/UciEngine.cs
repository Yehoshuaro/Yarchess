using System.Diagnostics;

namespace Yarchess.Core.Engine;

/// <summary>One MultiPV line. Cp and Mate are from the side to move's point of view.</summary>
public sealed record Candidate(string Move, int Cp, int? Mate, IReadOnlyList<string> Pv)
{
    /// <summary>Comparable score in centipawns; mates map to ±(2000 - distance).</summary>
    public int Eval => Mate is int m ? (m > 0 ? 2000 - m : -2000 - m) : Math.Clamp(Cp, -1500, 1500);

    /// <summary>Win chance 0..100 (lichess formula).</summary>
    public static double WinPercent(int cp) => 50 + 50 * (2 / (1 + Math.Exp(-0.00368208 * cp)) - 1);
}

public interface IAnalysisEngine : IDisposable
{

    /// <param name="movetimeMs">0 = no time limit; otherwise the search stops at depth or time, whichever comes first.</param>
    Task<IReadOnlyList<Candidate>> AnalyseAsync(string fen, int multiPv, int depth, int movetimeMs = 0, CancellationToken ct = default);
    Task NewGameAsync();
}

public interface IMoveEngine : IDisposable
{
    string BestMove(string fen, int movetimeMs);
    void NewGame();
}

/// <summary>Stockfish (or any UCI engine) as an external process.</summary>
public sealed class UciEngine : IAnalysisEngine, IMoveEngine
{
    readonly Process _p;
    int _multiPv = 1;

    public UciEngine(string path, int threads = 1, int hashMb = 32)
    {
        _p = new Process
        {
            StartInfo = new ProcessStartInfo(path)
            {
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            },
        };
        _p.Start();
        Send("uci");
        WaitFor("uciok");
        SetOption("Threads", threads.ToString());
        SetOption("Hash", hashMb.ToString());
        Ready();
    }

    public void Send(string cmd) { _p.StandardInput.WriteLine(cmd); _p.StandardInput.Flush(); }
    public void SetOption(string name, string value) => Send($"setoption name {name} value {value}");
    public void Ready() { Send("isready"); WaitFor("readyok"); }
    public void NewGame() { Send("ucinewgame"); Ready(); }
    public Task NewGameAsync() { NewGame(); return Task.CompletedTask; }
    public Task<IReadOnlyList<Candidate>> AnalyseAsync(string fen, int multiPv, int depth, int movetimeMs = 0, CancellationToken ct = default) =>
        Task.FromResult(Analyse(fen, multiPv, depth, movetimeMs));

    /// <summary>Plays at reduced strength (Stockfish: UCI_Elo 1320..3190).</summary>
    public void LimitStrength(int elo) { SetOption("UCI_LimitStrength", "true"); SetOption("UCI_Elo", elo.ToString()); Ready(); }

    string WaitFor(string prefix)
    {
        string? l;
        while ((l = _p.StandardOutput.ReadLine()) != null)
            if (l.StartsWith(prefix, StringComparison.Ordinal)) return l;
        throw new InvalidOperationException("UCI engine closed its output");
    }

    public IReadOnlyList<Candidate> Analyse(string fen, int multiPv, int depth, int movetimeMs = 0)
    {
        if (multiPv != _multiPv) { SetOption("MultiPV", multiPv.ToString()); _multiPv = multiPv; }
        Send($"position fen {fen}");
        Send(movetimeMs > 0 ? $"go depth {depth} movetime {movetimeMs}" : $"go depth {depth}");
        var raw = new List<string>();
        string? l;
        while ((l = _p.StandardOutput.ReadLine()) != null && !l.StartsWith("bestmove", StringComparison.Ordinal)) raw.Add(l);
        return ParseLines(raw);
    }

    /// <summary>Last info line per MultiPV index, best first. Shared with the browser (WASM) engine.</summary>
    public static IReadOnlyList<Candidate> ParseLines(IEnumerable<string> lines)
    {
        var res = new SortedDictionary<int, Candidate>();
        foreach (var l in lines) if (TryParseInfo(l, out int idx, out var c)) res[idx] = c!;
        return res.Values.OrderByDescending(c => c.Eval).ToList();
    }

    public static bool TryParseInfo(string line, out int multiPv, out Candidate? cand)
    {
        multiPv = 1; cand = null;
        if (!line.StartsWith("info", StringComparison.Ordinal) || !line.Contains(" pv ") || line.Contains("bound")) return false;
        var t = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        int cp = 0; int? mate = null; List<string>? pv = null;
        for (int i = 0; i < t.Length; i++)
        {
            switch (t[i])
            {
                case "multipv": multiPv = int.Parse(t[++i]); break;
                case "score":
                    if (t[i + 1] == "cp") cp = int.Parse(t[i + 2]); else mate = int.Parse(t[i + 2]);
                    i += 2; break;
                case "pv": pv = t.Skip(i + 1).ToList(); i = t.Length; break;
            }
        }
        if (pv == null || pv.Count == 0) return false;
        cand = new Candidate(pv[0], cp, mate, pv);
        return true;
    }

    public string BestMove(string fen, int movetimeMs)
    {
        Send($"position fen {fen}");
        Send($"go movetime {movetimeMs}");
        return WaitFor("bestmove").Split(' ')[1];
    }

    public void Dispose()
    {
        try { Send("quit"); _p.WaitForExit(1000); } catch { /* already gone */ }
        _p.Dispose();
    }
}

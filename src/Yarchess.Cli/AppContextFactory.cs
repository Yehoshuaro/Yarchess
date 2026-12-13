using Yarchess.Core.Data;
using Yarchess.Core.Engine;
using Yarchess.Core.Humanizer;

namespace Yarchess.Cli;

/// <summary>Composition root: resolves paths, loads data, wires engine + bot.</summary>
public sealed class AppContextFactory(Args args)
{
    public string Root { get; } = FindRoot(args.Get("data"));
    public string DataDir => Path.Combine(Root, "data");
    public BotConfig Config => _cfg ??= BotConfig.Load(Path.Combine(DataDir, "yarchess.json"));
    BotConfig? _cfg;

    public string Level => args.Get("level") ?? Config.Level;
    /// <summary>bullet | blitz | rapid | unlimited (strength profile); null = base config.</summary>
    public string? TimeControl => args.Get("tc");
    /// <summary>Config with the selected time-control overrides applied.</summary>
    public BotConfig BotConfig => _botCfg ??= Config.ForTimeControl(TimeControl);
    BotConfig? _botCfg;
    public int Seed => int.TryParse(args.Get("seed"), out var s) && s != 0 ? s : Environment.TickCount;

    static string FindRoot(string? explicitData)
    {
        if (explicitData != null) return Path.GetFullPath(Path.Combine(explicitData, ".."));
        var env = Environment.GetEnvironmentVariable("YARCHESS_HOME");
        if (env != null) return env;
        foreach (var start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
            for (var d = new DirectoryInfo(start); d != null; d = d.Parent)
                if (File.Exists(Path.Combine(d.FullName, "data", "profile.json"))) return d.FullName;
        throw new FileNotFoundException("data/profile.json not found. Run from the repo or set YARCHESS_HOME.");
    }

    public string StockfishPath()
    {
        var p = args.Get("stockfish") ?? Environment.GetEnvironmentVariable("YARCHESS_STOCKFISH");
        if (p != null) return p;
        var dir = Path.Combine(Root, "tools", "stockfish");
        if (Directory.Exists(dir))
        {
            var exe = Directory.EnumerateFiles(dir, "stockfish*", SearchOption.AllDirectories)
                .Where(f => OperatingSystem.IsWindows() ? f.EndsWith(".exe") : !Path.HasExtension(f))
                .OrderBy(f => f.Length).FirstOrDefault();
            if (exe != null) return exe;
        }
        return OperatingSystem.IsWindows() ? "stockfish.exe" : "stockfish"; // PATH
    }

    public UciEngine NewEngine()
    {
        try { return new UciEngine(StockfishPath()); }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or FileNotFoundException)
        {
            throw new InvalidOperationException(
                $"Stockfish not found ({StockfishPath()}). Run scripts/get-stockfish.ps1 (Windows) or scripts/get-stockfish.sh.", e);
        }
    }

    public OpeningBook LoadBook(PlayerProfile profile)
    {
        var book = OpeningBook.FromDictionary(profile.OpeningBook, Config.BookMaxPly, Config.BookExponent);
        var extra = Path.Combine(DataDir, "book.json");
        if (File.Exists(extra)) book.Merge(OpeningBook.Load(extra, Config.BookMaxPly, Config.BookExponent));
        return book;
    }

    public PlayerProfile LoadProfile() => PlayerProfile.Load(Path.Combine(DataDir, "profile.json"));

    public (YarchessBot Bot, UciEngine Engine) NewBot(int seed)
    {
        var profile = LoadProfile();
        var engine = NewEngine();
        return (new YarchessBot(engine, LoadBook(profile), profile.Level(Level), BotConfig, seed), engine);
    }
}

public sealed class Args
{
    readonly Dictionary<string, string> _opts = new(StringComparer.OrdinalIgnoreCase);
    public string Command { get; }
    public List<string> Positional { get; } = [];

    public Args(string[] argv)
    {
        Command = argv.Length > 0 && !argv[0].StartsWith("--") ? argv[0].ToLowerInvariant() : "";
        for (int i = Command == "" ? 0 : 1; i < argv.Length; i++)
        {
            if (argv[i].StartsWith("--"))
            {
                var key = argv[i][2..];
                _opts[key] = i + 1 < argv.Length && !argv[i + 1].StartsWith("--") ? argv[++i] : "true";
            }
            else Positional.Add(argv[i]);
        }
    }

    public string? Get(string key) => _opts.TryGetValue(key, out var v) ? v : null;
    public int Int(string key, int def) => int.TryParse(Get(key), out var v) ? v : def;
}

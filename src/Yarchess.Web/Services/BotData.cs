using Yarchess.Core.Data;
using Yarchess.Core.Engine;
using Yarchess.Core.Humanizer;

namespace Yarchess.Web.Services;

/// <summary>
/// Profile, opening book and config compiled into the assembly from the repo's data/ folder:
/// one source of truth and no extra requests at startup.
/// </summary>
public sealed class BotData
{
    const string Level = "prime";

    readonly PlayerProfile _profile;
    readonly OpeningBook _book;
    readonly BotConfig _config;

    BotData()
    {
        _profile = PlayerProfile.Parse(Read("profile.json"));
        _config = BotConfig.Parse(Read("yarchess.json"));
        _book = OpeningBook.FromDictionary(_profile.OpeningBook, _config.BookMaxPly, _config.BookExponent);
        _book.Merge(OpeningBook.Parse(Read("book.json"), _config.BookMaxPly, _config.BookExponent));
    }

    public static BotData Load() => new();

    public (YarchessBot Bot, BotConfig Config) CreateBot(IAnalysisEngine engine, string timeControl, int seed)
    {
        var cfg = _config.ForTimeControl(timeControl);
        return (new YarchessBot(engine, _book, _profile.Level(Level), cfg, seed), cfg);
    }

    static string Read(string name)
    {
        using var s = typeof(BotData).Assembly.GetManifestResourceStream("data/" + name)
                      ?? throw new FileNotFoundException("Embedded resource missing", name);
        using var r = new StreamReader(s);
        return r.ReadToEnd();
    }
}

using Yarchess.Core.Chess;
using Yarchess.Core.Data;

namespace Yarchess.Tests;

public class DataTests
{
    const string Sample = """
        [Event "Live Chess"]
        [White "Me"]
        [Black "Opp"]
        [Result "1-0"]

        1. e4 {[%clk 0:00:59.9]} e5 2. Nf3 (2. f4 exf4) Nc6 3. d4 exd4 4. Nxd4 $1 Nxd4 5. Qxd4 1-0

        [Event "Live Chess"]
        [White "Opp"]
        [Black "Me"]
        [Result "0-1"]

        1. e4 d5 2. exd5 Qxd5 3. Nc3 Qe6+ 0-1
        """;

    [Fact]
    public void Pgn_parses_comments_variations_and_nags()
    {
        var games = Pgn.Parse(Sample);
        Assert.Equal(2, games.Count);
        Assert.Equal(["e4", "e5", "Nf3", "Nc6", "d4", "exd4", "Nxd4", "Nxd4", "Qxd4"], games[0].San);
        Assert.Equal("d1d4", games[0].ToUci()![^1]);
    }

    [Fact]
    public void Book_built_from_player_moves_only()
    {
        var book = OpeningBook.Build(Pgn.Parse(Sample), ["Me"]);
        Assert.Equal(1.5, book.Entries(true, "")!["e2e4"]);           // win weighs 1.5
        Assert.True(book.Entries(true, "e2e4 e7e5")!.ContainsKey("g1f3"));
        Assert.Null(book.Entries(false, ""));                           // opponent's moves are not learned
        Assert.True(book.Entries(false, "e2e4")!.ContainsKey("d7d5"));
        Assert.False(book.Entries(true, "")!.ContainsKey("d7d5"));
    }

    [Fact]
    public void Book_pick_is_weighted_reproducible_and_stops_out_of_book()
    {
        var book = new OpeningBook { MaxPly = 4 };
        book.Add(true, "", "e2e4", 152);
        book.Add(true, "", "g1f3", 4);
        var picks = Enumerable.Range(0, 500).Select(i => book.Pick(true, [], new Random(i))).ToList();
        Assert.True(picks.Count(p => p == "e2e4") > 400);
        Assert.Equal(book.Pick(true, [], new Random(7)), book.Pick(true, [], new Random(7)));
        Assert.Null(book.Pick(true, ["a2a3"], new Random(1)));
        Assert.Null(book.Pick(true, ["a", "b", "c", "d"], new Random(1)));
    }

    [Fact]
    public void Profile_and_config_load_from_repo_data()
    {
        var dir = FindData();
        var p = PlayerProfile.Load(Path.Combine(dir, "profile.json"));
        Assert.Equal(16, p.Prime.Phases["opening"].CplQuantiles["0.5"]);
        Assert.NotNull(p.OpeningBook);
        var cfg = BotConfig.Load(Path.Combine(dir, "yarchess.json"));
        Assert.Equal(8, cfg.MultiPv);
        Assert.True(cfg.Weights.LongCastle > cfg.Weights.ShortCastle);
    }

    internal static string FindData()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
            if (File.Exists(Path.Combine(d.FullName, "data", "profile.json"))) return Path.Combine(d.FullName, "data");
        throw new DirectoryNotFoundException("data");
    }
}

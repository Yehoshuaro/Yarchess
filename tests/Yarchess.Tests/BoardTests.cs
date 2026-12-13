using Yarchess.Core.Chess;

namespace Yarchess.Tests;

public class BoardTests
{
    const string Kiwipete = "r3k2r/p1ppqpb1/bn2pnp1/3PN3/1p2P3/2N2Q1p/PPPBBPPP/R3K2R w KQkq - 0 1";

    static long Perft(Board b, int depth)
    {
        if (depth == 0) return 1;
        long n = 0;
        foreach (var m in b.LegalMoves()) { var c = b.Clone(); c.MakeMove(m); n += Perft(c, depth - 1); }
        return n;
    }

    [Theory]
    [InlineData(Board.StartFen, 1, 20)]
    [InlineData(Board.StartFen, 3, 8902)]
    [InlineData(Kiwipete, 1, 48)]
    [InlineData(Kiwipete, 2, 2039)]
    [InlineData("8/2p5/3p4/KP5r/1R3p1k/8/4P1P1/8 w - - 0 1", 3, 2812)]
    [InlineData("r3k2r/Pppp1ppp/1b3nbN/nP6/BBP1P3/q4N2/Pp1P2PP/R2Q1RK1 w kq - 0 1", 2, 264)]
    public void Perft_matches_reference(string fen, int depth, long expected) =>
        Assert.Equal(expected, Perft(Board.FromFen(fen), depth));

    [Fact]
    public void Fen_roundtrip() => Assert.Equal(Kiwipete, Board.FromFen(Kiwipete).ToFen());

    [Fact]
    public void San_and_parse_roundtrip()
    {
        var b = Board.Start();
        Assert.Equal("Nf3", b.ToSan("g1f3"));
        Assert.Equal("e2e4", b.ParseMove("e4"));
        Assert.Equal("e2e4", b.ParseMove("e2e4"));
        Assert.Null(b.ParseMove("e5"));
    }

    [Fact]
    public void Fools_mate_is_marked_and_detected()
    {
        var b = Board.Start();
        foreach (var m in new[] { "f2f3", "e7e5", "g2g4" }) b.MakeMove(m);
        Assert.Equal("Qh4#", b.ToSan("d8h4"));
        b.MakeMove("d8h4");
        Assert.True(b.InCheck());
        Assert.Empty(b.LegalMoves());
    }

    [Fact]
    public void Castling_and_disambiguation_san()
    {
        var b = Board.FromFen("r3k2r/8/8/8/8/8/8/R3K2R w KQkq - 0 1");
        Assert.Equal("O-O-O", b.ToSan("e1c1"));
        Assert.Equal("e1g1", b.ParseMove("0-0"));
        Assert.Equal("Rad1", Board.FromFen("4k3/8/8/8/8/8/8/R4RK1 w - - 0 1").ToSan("a1d1"));
        var n = Board.FromFen("4k3/8/8/8/8/2N3N1/8/4K3 w - - 0 1");
        Assert.Equal("Nce4", n.ToSan("c3e4"));
    }

    [Fact]
    public void Promotion_parse_variants()
    {
        var b = Board.FromFen("8/P6k/8/8/8/8/8/K7 w - - 0 1");
        Assert.Equal("a7a8q", b.ParseMove("a8=Q"));
        Assert.Equal("a7a8n", b.ParseMove("a8N"));
    }

    [Fact]
    public void Phase_detection()
    {
        Assert.Equal(Phase.Opening, Board.Start().GetPhase(12, 30));
        Assert.Equal(Phase.Endgame, Board.FromFen("4k3/pp6/8/8/8/8/PP6/R3K3 w - - 0 40").GetPhase(12, 30));
    }
}

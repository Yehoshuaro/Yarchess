using Yarchess.Core.Chess;
using Yarchess.Core.Match;

namespace Yarchess.Cli;

internal sealed class ConsolePlayer(bool white) : IPlayer
{
    public string Name => "Human";

    public Task<string?> GetMoveAsync(Board board, IReadOnlyList<string> history) => Task.FromResult(Read(board));

    string? Read(Board board)
    {
        Console.WriteLine();
        Console.Write(board.Ascii(white));
        while (true)
        {
            Console.Write(board.InCheck() ? "Шах! Твой ход: " : "Твой ход: ");
            var line = Console.ReadLine();
            if (line == null) return null;
            line = line.Trim();
            if (line.Length == 0) continue;
            switch (line.ToLowerInvariant())
            {
                case "resign": return null;
                case "board": Console.Write(board.Ascii(white)); continue;
                case "moves": Console.WriteLine(string.Join(' ', board.LegalMoves().Select(board.ToSan))); continue;
            }
            var m = board.ParseMove(line);
            if (m != null) return m;
            Console.WriteLine("Нелегальный ход. 'moves' — список.");
        }
    }
}

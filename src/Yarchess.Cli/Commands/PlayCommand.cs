using Yarchess.Core.Chess;
using Yarchess.Core.Match;

namespace Yarchess.Cli.Commands;

internal static class PlayCommand
{
    public static async Task RunAsync(AppContextFactory ctx, Args a)
    {
        int games = a.Int("games", 15), seed = ctx.Seed;
        string color = a.Get("color") ?? "alt";
        var (bot, engine) = ctx.NewBot(seed);
        using var _ = engine;
        var botPlayer = new BotPlayer(bot);
        Directory.CreateDirectory(Path.Combine(ctx.Root, "games"));
        var pgnPath = Path.Combine(ctx.Root, "games", $"match-{DateTime.Now:yyyyMMdd-HHmm}.pgn");
        double me = 0, him = 0;

        Console.WriteLine($"Матч {games} партий против Yarchess, seed {seed}. PGN: {pgnPath}");
        Console.WriteLine("Ходы: e4, Nf3, O-O, exd5 или e2e4. Команды: resign, moves, board.\n");

        for (int g = 1; g <= games; g++)
        {
            bool humanWhite = color switch { "white" => true, "black" => false, _ => g % 2 == 1 };
            var human = new ConsolePlayer(humanWhite);
            Console.WriteLine($"=== Партия {g}/{games}: ты играешь {(humanWhite ? "белыми" : "чёрными")} ===");
            var rec = humanWhite
                ? await GameRunner.PlayAsync(human, botPlayer, (b, m, s) => OnMove(b, s, humanWhite))
                : await GameRunner.PlayAsync(botPlayer, human, (b, m, s) => OnMove(b, s, humanWhite));
            double sc = GameRunner.ScoreFor(rec.Result, humanWhite);
            me += sc; him += 1 - sc;
            Console.WriteLine($"\nИтог: {rec.Result} ({rec.Termination}). Счёт: ты {me} — {him} Yarchess\n");

            var headers = new Dictionary<string, string>
            {
                ["Event"] = "Yarchess match",
                ["Site"] = "local",
                ["Date"] = DateTime.Now.ToString("yyyy.MM.dd"),
                ["Round"] = g.ToString(),
                ["White"] = humanWhite ? "Player" : "Yarchess",
                ["Black"] = humanWhite ? "Yarchess" : "Player",
                ["Result"] = rec.Result,
                ["Termination"] = rec.Termination,
                ["Annotator"] = $"seed {seed}, level {ctx.Level}",
            };
            var comments = BotComments(rec, botPlayer, !humanWhite);
            File.AppendAllText(pgnPath, Pgn.Write(headers, rec.San, rec.Result, comments));
            if (g < games && !Ask("Следующая партия? [Enter = да, q = выход] ")) break;
        }
        Console.WriteLine($"Финальный счёт: ты {me} — {him} Yarchess. Партии в {pgnPath}");
    }

    static List<string?> BotComments(GameRecord rec, BotPlayer bot, bool botWhite)
    {
        var res = new List<string?>();
        int k = 0;
        for (int i = 0; i < rec.San.Count; i++)
            res.Add((i % 2 == 0) == botWhite && k < bot.Decisions.Count ? bot.Decisions[k++].Comment : null);
        return res;
    }

    static void OnMove(Board b, string san, bool humanWhite)
    {
        bool botMoved = b.WhiteToMove == humanWhite; // side to move now is the human -> bot just moved
        if (botMoved) Console.WriteLine($"\nYarchess: {san}");
    }

    static bool Ask(string q)
    {
        Console.Write(q);
        var l = Console.ReadLine();
        return l == null || !l.Trim().Equals("q", StringComparison.OrdinalIgnoreCase);
    }
}

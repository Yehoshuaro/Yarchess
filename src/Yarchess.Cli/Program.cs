using System.Text;
using Yarchess.Cli;
using Yarchess.Cli.Commands;

Console.OutputEncoding = Encoding.UTF8;
var cli = new Args(args);
var ctx = new AppContextFactory(cli);

try
{
    switch (cli.Command)
    {
        case "play": await PlayCommand.RunAsync(ctx, cli); break;
        case "uci": UciMode.Run(ctx); break;
        case "calibrate": await CalibrateCommand.RunAsync(ctx, cli); break;
        case "build-book": DataCommands.BuildBook(ctx, cli); break;
        case "stats": DataCommands.Stats(ctx, cli); break;
        case "" when Console.IsInputRedirected: UciMode.Run(ctx); break; // a chess GUI starts the exe without arguments
        default: Help(); break;
    }
}
catch (InvalidOperationException e)
{
    Console.Error.WriteLine(e.Message);
    return 1;
}
return 0;

static void Help() => Console.WriteLine("""
    Yarchess — шахматный бот по партиям автора.

      yarchess play       [--tc bullet|blitz|rapid|unlimited] [--games 15] [--seed N] [--color alt|white|black]
      yarchess uci        UCI-движок для Arena / Lucas Chess / CuteChess
      yarchess calibrate  [--tc blitz] [--games 50] [--elo 1900] [--movetime 100] [--judge] [--seed N]
      yarchess build-book [--pgn data/raw]   дебютная книга из PGN -> data/book.json
      yarchess stats      [--pgn data/raw]   стиль по PGN

    Общие: --stockfish <path>  --data <dir>
    """);

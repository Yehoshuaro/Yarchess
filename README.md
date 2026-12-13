# Yarchess bot
A chess bot that plays like me.

I made this just for fun. I wanted to keep my chess "skills" somewhere, with all my habits and mistakes. So I built a bot that plays the way I do.

**Play it here: https://yehoshuaro.github.io/Yarchess/**

You can try to play against "me". It works in the browser, on a phone too.

## What I can say about this bot

Is it really like me? Honestly, not 100%. You can't copy a human player exactly, and I don't try. But the bot has my style in a rough, abstract way:
- it plays my favourite openings (1.e4 as White, ...d5 as Black)
- it likes to castle long
- it likes checks and captures
- it makes mistakes about as often as I do, and sometimes it blunders, like I do. Of course it should. It's not an ideal bot, it is a bot that tries to copy my games. And I am definitely not a grandmaster
- it plays faster in blitz and bullet, and slower in rapid, close to my real games. It is not exact: sometimes I play fast, sometimes I think for a long time, and fast moves are where I blunder. The bot copies this with a random time range

For me it's fun to watch the bot and see how I play from the outside. If you play against it, you will know a bit about my chess. Honestly, my own style is quite annoying to play against, especially for me. I didn't even understand that until today

## How it works (the short version)

The bot does not "think" like a neural network. It uses a simple idea:

1. **Opening book.** In the first moves, it picks moves from a small book made from my games. Only lines that appear many times are in the book
2. **Stockfish gives candidates.** For every move, Stockfish suggests a few good moves and how good each one is
3. **The bot chooses like a human.** A strong engine always plays the best move. I don't. So the bot picks a move that loses about as much as I usually lose in this phase of the game. Sometimes it picks a real blunder, because I do that too
4. **Style weights.** Moves with checks, captures or long castling get a small bonus, because that is how I like to play
5. **Time control matters.** Bullet, blitz and rapid have different settings, but the difficulty is almost the same. The bot is a bit more accurate when it has more time, like a real player.

The "my style" numbers are in `data/profile.json` and `data/yarchess.json`. They are only statistics, not my games.



## Run it yourself

You need the .NET 10 SDK. Then, on Windows:

```
powershell -ExecutionPolicy Bypass -File scripts\run-web.ps1
```

This opens the site on `http://localhost:5000`. The first run downloads some files (the `wasm-tools` workload and the Stockfish engine for the browser).

You can also use the command line version:

```
dotnet run --project src/Yarchess.Cli -- play --tc blitz
```

Or connect it to a chess GUI (Arena, Lucas Chess, CuteChess) as a UCI engine:

```
dotnet run --project src/Yarchess.Cli -- uci
```

## Project structure

- `src/Yarchess.Core` - board, moves, the bot logic
- `src/Yarchess.Cli` - console game and UCI mode
- `src/Yarchess.Web` - the website (Blazor WebAssembly)
- `tests` - unit tests
- `data` - opening book and style settings

## Privacy

My original games are not in this repo. Only anonymous statistics and a small opening book (lines that were played in at least 3 games) are included.

## Credits and license

- [Stockfish](https://stockfishchess.org/) is used as the chess engine (GPL-3.0). It is not modified. This project is not affiliated with or endorsed by the Stockfish team.
- Piece images are from Colin M.L. Burnett (CC BY-SA)
- The code is licensed under GPL-3.0. See `LICENSE` and `THIRD-PARTY.txt`

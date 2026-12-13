using System.Text.Json;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Yarchess.Core.Match;
using Yarchess.Web.Services;

namespace Yarchess.Web;

public partial class Play : IAsyncDisposable
{
    const int TickMs = 100;
    static readonly (string Value, string Text)[] Colors = [("alt", "По очереди"), ("white", "Белые"), ("black", "Чёрные"), ("random", "Случайно")];

    [Inject] IJSRuntime JS { get; set; } = default!;

    IJSObjectReference? js;
    DotNetObjectReference<Play>? self;
    ElementReference boardEl, movesEl;
    PeriodicTimer? ticker;
    CancellationTokenSource? botCts;

    BotData? data;
    BrowserEngine? engine;
    BrowserStorage? storage;
    GameSession? session;
    List<SavedGame> history = [];

    bool orientationWhite = true, thinking, loaded, clearArmed;
    string newColor = "alt", newTc = TimeControl.Blitz.Id, status = "Загрузка…";
    string? promo;

    TimeControl ShownControl => session?.Control ?? TimeControl.Get(newTc);
    bool HumanWhite => session?.HumanWhite ?? true;
    bool Ongoing => session is { IsOver: false };
    bool CanTakeback => session is { CanTakeback: true } && !thinking;
    double MyTotal => history.Sum(g => g.MyScore);
    double BotTotal => history.Count - MyTotal;
    string StatusClass => thinking ? "thinking" : session?.IsOver == true ? "over" : "";

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!firstRender)
        {
            if (js != null) await js.InvokeVoidAsync("scrollMoves", movesEl);
            return;
        }
        try
        {
            js = await JS.InvokeAsync<IJSObjectReference>("import", "./js/yarchess.js");
            self = DotNetObjectReference.Create(this);
            await js.InvokeVoidAsync("initBoard", boardEl, self);
            data = BotData.Load();
            engine = new BrowserEngine(js);
            storage = new BrowserStorage(js);
            history = await storage.LoadHistoryAsync();
            loaded = true;

            if (await TryRestoreAsync()) status = session!.HumanTurn ? "Партия восстановлена. Ваш ход" : "Партия восстановлена";
            else status = "Выберите контроль и нажмите «Играть»";

            await SyncBoard();
            StateHasChanged();
            _ = TickLoop();
            await MaybeBotMove();
        }
        catch (Exception e)
        {
            status = "Ошибка загрузки: " + e.Message;
            StateHasChanged();
        }
    }

    async Task<bool> TryRestoreAsync()
    {
        var cur = await storage!.LoadCurrentAsync();
        if (cur == null || cur.Uci.Count == 0) return false;
        try
        {
            var tc = TimeControl.Get(cur.TimeControl);
            var (bot, cfg) = data!.CreateBot(engine!, tc.Id, cur.Seed);
            var s = new GameSession(bot, cfg, tc, cur.HumanWhite, cur.Seed, ChessClock.System(), cur.Uci, cur.Notes, cur.WhiteMs, cur.BlackMs);
            if (s.IsOver) return false;
            session = s;
            newTc = tc.Id;
            orientationWhite = s.HumanWhite;
            return true;
        }
        catch (InvalidOperationException) { return false; } // corrupted save: start fresh
    }

    bool ColorFor(string c) => c switch
    {
        "white" => true,
        "black" => false,
        "random" => Random.Shared.Next(2) == 0,
        _ => history.Count % 2 == 0,
    };

    async Task StartNew()
    {
        CancelBot();
        if (session is { IsOver: false } s && s.Game.Uci.Count >= 2)
        {
            s.Resign();
            await OnFinishedAsync();
        }
        _ = js!.InvokeVoidAsync("prefetchEngine").AsTask(); // Stockfish downloads only from here on
        var tc = TimeControl.Get(newTc);
        int seed = Random.Shared.Next(1, int.MaxValue);
        var (bot, cfg) = data!.CreateBot(engine!, tc.Id, seed);
        session = new GameSession(bot, cfg, tc, ColorFor(newColor), seed, ChessClock.System());
        orientationWhite = session.HumanWhite;
        promo = null;
        status = session.HumanWhite ? "Вы играете белыми. Ваш ход" : "Вы играете чёрными";
        await js!.InvokeVoidAsync("cancelPremove");
        await SaveCurrentAsync();
        await SyncBoard();
        StateHasChanged();
        await MaybeBotMove();
    }

    [JSInvokable]
    public async Task OnUserMove(string orig, string dest)
    {
        if (session is not { IsOver: false, HumanTurn: true } s || thinking) { await SyncBoard(); return; }
        var moves = s.Game.Board.LegalMoves().Where(m => m[..4] == orig + dest).ToList();
        if (moves.Count == 0) { await SyncBoard(); return; }
        if (moves.Count > 1)
        {
            if (s.Control == TimeControl.Bullet) { await HumanMove(orig + dest + "q"); return; } // no time for a dialog in bullet
            promo = orig + dest;
            StateHasChanged();
            return;
        }
        await HumanMove(moves[0]);
    }

    async Task Promote(char piece)
    {
        var m = promo + piece;
        promo = null;
        await HumanMove(m);
    }

    async Task HumanMove(string uci)
    {
        if (session is not { IsOver: false } s) return;
        s.ApplyHuman(uci);
        await AfterMoveAsync(fromBot: false);
        await MaybeBotMove();
    }

    async Task MaybeBotMove()
    {
        if (session is not { IsOver: false, HumanTurn: false } s || thinking) return;
        botCts = new CancellationTokenSource();
        thinking = true;
        status = "Yarchess думает…";
        await SyncBoard();
        StateHasChanged();
        try
        {
            if (!await s.PlayBotMoveAsync((ms, ct) => Task.Delay(TimeSpan.FromMilliseconds(ms), ct), botCts.Token)) return;
        }
        catch (OperationCanceledException) { return; }
        catch (JSException e)
        {
            status = "Движок не ответил: " + e.Message;
            return;
        }
        finally
        {
            thinking = false;
            StateHasChanged();
        }
        await AfterMoveAsync(fromBot: true);
    }

    async Task AfterMoveAsync(bool fromBot)
    {
        var s = session!;
        if (s.IsOver) await OnFinishedAsync();
        else
        {
            status = s.HumanTurn ? (s.Game.Board.InCheck() ? "Шах. Ваш ход" : "Ваш ход") : "Ход соперника";
            await SaveCurrentAsync();
        }
        await SyncBoard(playPremove: fromBot && !s.IsOver);
        StateHasChanged();
    }

    async Task OnFinishedAsync()
    {
        var s = session!;
        history.Add(GameExport.ToSaved(s, history.Count + 1));
        await storage!.SaveHistoryAsync(history);
        await storage.ClearCurrentAsync();
        string head = s.HumanScore == 1 ? "Вы выиграли" : s.HumanScore == 0 ? "Победил Yarchess" : "Ничья";
        status = $"{head} · {s.Result} · {GameExport.TerminationText(s.Termination)}";
    }

    async Task Takeback()
    {
        if (!CanTakeback) return;
        session!.Takeback();
        status = "Ход отменён. Ваш ход";
        await SaveCurrentAsync();
        await SyncBoard();
    }

    async Task Resign()
    {
        if (session is not { IsOver: false } s) return;
        CancelBot();
        s.Resign();
        await OnFinishedAsync();
        await SyncBoard();
    }

    async Task Flip()
    {
        orientationWhite = !orientationWhite;
        await SyncBoard();
    }

    async Task TickLoop()
    {
        ticker = new PeriodicTimer(TimeSpan.FromMilliseconds(TickMs));
        while (await ticker.WaitForNextTickAsync())
        {
            if (session is not { IsOver: false } s || !s.Clock.Running) continue;
            if (s.CheckFlag())
            {
                CancelBot();
                await js!.InvokeVoidAsync("cancelPremove");
                await OnFinishedAsync();
                await SyncBoard();
            }
            StateHasChanged();
        }
    }

    void CancelBot()
    {
        botCts?.Cancel();
        thinking = false;
    }

    Task SaveCurrentAsync() => session is { } s
        ? storage!.SaveCurrentAsync(new CurrentGame(s.HumanWhite, s.Seed, s.Control.Id, [.. s.Game.Uci], [.. s.Notes],
            s.Clock.Remaining(true), s.Clock.Remaining(false)))
        : Task.CompletedTask;

    async Task SyncBoard(bool playPremove = false)
    {
        if (js == null) return;
        var b = session?.Game.Board ?? Core.Chess.Board.Start();
        var dests = new Dictionary<string, List<string>>();
        bool canMove = session is { IsOver: false, HumanTurn: true } && !thinking && promo == null;
        if (canMove)
            foreach (var m in b.LegalMoves())
            {
                if (!dests.TryGetValue(m[..2], out var l)) dests[m[..2]] = l = [];
                if (!l.Contains(m[2..4])) l.Add(m[2..4]);
            }
        var uci = session?.Game.Uci;
        string[]? last = uci is { Count: > 0 } ? [uci[^1][..2], uci[^1][2..4]] : null;
        var state = new BoardState(b.ToFen(), orientationWhite ? "white" : "black", b.WhiteToMove ? "white" : "black",
            HumanWhite ? "white" : "black", dests, last, b.InCheck(), playPremove && canMove);
        await js.InvokeVoidAsync("setBoard", JsonSerializer.Serialize(state, WebJsonContext.Default.BoardState));
    }

    long Remaining(bool white) => session?.Clock.Remaining(white) ?? ShownControl.BaseMs;
    bool ClockActive(bool white) => session is { IsOver: false } s && s.Clock.Running && s.Clock.WhiteToMove == white;
    string Cls(int i) => "mv" + (i == session!.Game.San.Count - 1 ? " last" : "");
    static string PieceName(char p) => p switch { 'q' => "queen", 'r' => "rook", 'b' => "bishop", _ => "knight" };
    static string ResultMark(SavedGame g) => g.MyScore == 1 ? "1" : g.MyScore == 0 ? "0" : "½";
    static string ResultCls(SavedGame g) => g.MyScore == 1 ? "win" : g.MyScore == 0 ? "loss" : "draw";

    Task DownloadCurrent() => session is { } s
        ? Download($"yarchess-game-{DateTime.Now:yyyyMMdd-HHmm}.pgn",
            s.IsOver && history.Count > 0 ? history[^1].Pgn : GameExport.Pgn(s, history.Count + 1, "*", "в процессе"))
        : Task.CompletedTask;

    Task DownloadOne(SavedGame g) => Download($"yarchess-game-{g.Number}.pgn", g.Pgn);
    Task DownloadAll() => Download($"yarchess-all-{DateTime.Now:yyyyMMdd}.pgn", string.Concat(history.Select(g => g.Pgn)));
    Task DownloadReport() => Download($"yarchess-report-{DateTime.Now:yyyyMMdd}.csv", GameExport.Csv(history), "text/csv");

    async Task ClearHistory()
    {
        if (!clearArmed) { clearArmed = true; return; }
        clearArmed = false;
        history = [];
        await storage!.SaveHistoryAsync(history);
    }

    async Task Download(string name, string text, string mime = "application/x-chess-pgn") =>
        await js!.InvokeVoidAsync("download", name, text, mime);

    public async ValueTask DisposeAsync()
    {
        botCts?.Cancel();
        ticker?.Dispose();
        self?.Dispose();
        if (js != null) { try { await js.DisposeAsync(); } catch (JSDisconnectedException) { } }
    }
}

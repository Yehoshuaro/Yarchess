using Microsoft.JSInterop;
using Yarchess.Core.Engine;

namespace Yarchess.Web.Services;

/// <summary>Stockfish compiled to WebAssembly in a Web Worker (wwwroot/js/yarchess.js), started on first use.</summary>
public sealed class BrowserEngine(IJSObjectReference js) : IAnalysisEngine
{
    public async Task<IReadOnlyList<Candidate>> AnalyseAsync(string fen, int multiPv, int depth, int movetimeMs = 0, CancellationToken ct = default)
    {
        var lines = await js.InvokeAsync<string>("analyse", ct, fen, multiPv, depth, movetimeMs);
        return UciEngine.ParseLines(lines.Split('\n'));
    }

    public Task NewGameAsync() => js.InvokeVoidAsync("newGame").AsTask();
    public void Dispose() { }
}

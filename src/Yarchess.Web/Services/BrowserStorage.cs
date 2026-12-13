using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Microsoft.JSInterop;

namespace Yarchess.Web.Services;

/// <summary>localStorage with source-generated JSON.</summary>
public sealed class BrowserStorage(IJSObjectReference js)
{
    const string HistoryKey = "yarchess.history.v1";
    const string CurrentKey = "yarchess.current.v3";

    public async Task<List<SavedGame>> LoadHistoryAsync() =>
        await LoadAsync(HistoryKey, WebJsonContext.Default.ListSavedGame) ?? [];

    public Task SaveHistoryAsync(List<SavedGame> history) => SaveAsync(HistoryKey, history, WebJsonContext.Default.ListSavedGame);
    public Task<CurrentGame?> LoadCurrentAsync() => LoadAsync(CurrentKey, WebJsonContext.Default.CurrentGame);
    public Task SaveCurrentAsync(CurrentGame game) => SaveAsync(CurrentKey, game, WebJsonContext.Default.CurrentGame);
    public async Task ClearCurrentAsync() => await js.InvokeVoidAsync("save", CurrentKey, "");

    async Task SaveAsync<T>(string key, T value, JsonTypeInfo<T> type) =>
        await js.InvokeVoidAsync("save", key, JsonSerializer.Serialize(value, type));

    async Task<T?> LoadAsync<T>(string key, JsonTypeInfo<T> type) where T : class
    {
        var s = await js.InvokeAsync<string?>("load", key);
        if (string.IsNullOrWhiteSpace(s)) return null;
        try { return JsonSerializer.Deserialize(s, type); }
        catch (JsonException) { return null; }
    }
}

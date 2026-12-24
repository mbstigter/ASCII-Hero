using ASCII_Hero.Client.Game.Storage;
using Microsoft.JSInterop;

namespace ASCII_Hero.Client.Game.Browser;

/// <summary>Isolates browser localStorage access from game state.</summary>
public sealed class BrowserGameSaveStorage(IJSRuntime jsRuntime) : IGameSaveStorage, IAsyncDisposable
{
    private const string ModulePath = "./js/game-storage.js";
    private IJSObjectReference? _module;

    public async Task<string?> ReadAsync()
    {
        try
        {
            _module = await jsRuntime.InvokeAsync<IJSObjectReference>("import", ModulePath);
            return await _module.InvokeAsync<string?>("read");
        }
        catch (JSException ex)
        {
            throw new GameSaveStorageException(ex.Message, ex);
        }
    }

    public async Task WriteAsync(string data)
    {
        if (_module is null)
        {
            throw new InvalidOperationException("Storage must be read before writing.");
        }
        try
        {
            await _module.InvokeVoidAsync("write", data);
        }
        catch (JSException ex)
        {
            throw new GameSaveStorageException(ex.Message, ex);
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_module is not null)
        {
            await _module.DisposeAsync();
        }
        GC.SuppressFinalize(this);
    }
}

using ASCII_Hero.Client.Game.Browser;
using ASCII_Hero.Client.Game.Storage;
using Microsoft.JSInterop;

namespace ASCII_Hero.Tests.Browser;

[TestClass]
public sealed class BrowserGameSaveStorageTests
{
    private sealed class StorageModule : IJSObjectReference
    {
        public string? Data { get; set; }
        public bool FailRead { get; set; }
        public bool FailWrite { get; set; }
        public bool Disposed { get; private set; }

        public ValueTask<T> InvokeAsync<T>(string identifier, object?[]? args) => InvokeAsync<T>(identifier, CancellationToken.None, args);
        public ValueTask<T> InvokeAsync<T>(string identifier, CancellationToken cancellationToken, object?[]? args)
        {
            if (identifier == "read")
            {
                if (FailRead) throw new JSException("read blocked");
                return ValueTask.FromResult((T)(object?)Data!);
            }
            if (identifier == "write")
            {
                if (FailWrite) throw new JSException("write blocked");
                Data = (string)args![0]!;
                return ValueTask.FromResult(default(T)!);
            }
            throw new InvalidOperationException(identifier);
        }
        public ValueTask DisposeAsync()
        {
            Disposed = true;
            return ValueTask.CompletedTask;
        }
    }

    private sealed class StorageRuntime(StorageModule module) : IJSRuntime
    {
        public ValueTask<T> InvokeAsync<T>(string identifier, object?[]? args) => InvokeAsync<T>(identifier, CancellationToken.None, args);
        public ValueTask<T> InvokeAsync<T>(string identifier, CancellationToken cancellationToken, object?[]? args)
        {
            Assert.AreEqual("import", identifier);
            Assert.AreEqual("./js/game-storage.js", args![0]);
            return ValueTask.FromResult((T)(object)module);
        }
    }

    [TestMethod]
    public async Task BrowserAdapter_ReadsWritesAndDisposesModule()
    {
        var module = new StorageModule { Data = "old" };
        var storage = new BrowserGameSaveStorage(new StorageRuntime(module));
        Assert.AreEqual("old", await storage.ReadAsync());
        await storage.WriteAsync("new");
        Assert.AreEqual("new", module.Data);
        await storage.DisposeAsync();
        Assert.IsTrue(module.Disposed);
    }

    [TestMethod]
    public async Task BrowserAdapter_ConvertsStorageErrors()
    {
        var module = new StorageModule { FailRead = true };
        var storage = new BrowserGameSaveStorage(new StorageRuntime(module));
        await Assert.ThrowsExactlyAsync<GameSaveStorageException>(storage.ReadAsync);
        module.FailRead = false;
        await storage.ReadAsync();
        module.FailWrite = true;
        await Assert.ThrowsExactlyAsync<GameSaveStorageException>(() => storage.WriteAsync("data"));
    }
}

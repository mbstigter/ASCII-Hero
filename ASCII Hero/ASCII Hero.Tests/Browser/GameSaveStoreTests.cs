using System.Text.Json;
using ASCII_Hero.Client.Game.Browser;
using ASCII_Hero.Client.Game.Storage;
using ASCII_Hero.Client.Game.World;
using Microsoft.JSInterop;

namespace ASCII_Hero.Tests.Browser;

[TestClass]
public sealed class GameSaveStoreTests
{
    private sealed class MemoryStorage : IGameSaveStorage
    {
        public string? Data { get; set; }
        public int Writes { get; private set; }
        public bool FailRead { get; set; }
        public bool FailWrite { get; set; }
        public TaskCompletionSource? WriteGate { get; set; }
        public TaskCompletionSource WriteStarted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<string?> ReadAsync() => FailRead
            ? Task.FromException<string?>(new GameSaveStorageException("read blocked", new JSException("read blocked")))
            : Task.FromResult(Data);

        public async Task WriteAsync(string data)
        {
            WriteStarted.TrySetResult();
            if (WriteGate is not null)
            {
                await WriteGate.Task;
            }
            if (FailWrite)
            {
                throw new GameSaveStorageException("write blocked", new JSException("write blocked"));
            }
            Data = data;
            Writes++;
        }
    }

    private static GameSaveData Save(int score = 50) => new("Amber", "retro-id", new(StringComparer.Ordinal)
    {
        ["World"] = new(true, score, WorldCompletionRating.Silver),
        ["_EasterEggs/Secret"] = new(false, 10, WorldCompletionRating.None),
    });

    [TestMethod]
    public async Task SaveAndLoad_RoundTripsProgressAndPreferences()
    {
        var storage = new MemoryStorage();
        var store = new GameSaveStore(storage);
        Assert.IsNull(await store.LoadAsync());
        await store.SaveAsync(Save());
        using var document = JsonDocument.Parse(storage.Data!);
        Assert.AreEqual(1, document.RootElement.GetProperty("version").GetInt32());
        Assert.AreEqual("Silver", document.RootElement.GetProperty("worlds").GetProperty("World").GetProperty("bestMedal").GetString());

        var restored = await new GameSaveStore(storage).LoadAsync();
        Assert.IsNotNull(restored);
        Assert.AreEqual("Amber", restored.InterfaceColor);
        Assert.AreEqual("retro-id", restored.PresetId);
        Assert.AreEqual(new SavedWorldProgress(true, 50, WorldCompletionRating.Silver), restored.Worlds["World"]);
        Assert.AreEqual(new SavedWorldProgress(false, 10, WorldCompletionRating.None), restored.Worlds["_EasterEggs/Secret"]);
    }

    [TestMethod]
    [DataRow("not json")]
    [DataRow("{\"version\":2}")]
    [DataRow("{\"version\":\"1\"}")]
    [DataRow("{\"version\":1,\"interfaceColor\":\"Green\",\"presetId\":\"a\",\"worlds\":{\"x\":{\"completed\":true,\"highScore\":-1,\"bestMedal\":\"Gold\"}}}")]
    [DataRow("{\"version\":1,\"interfaceColor\":\"Green\",\"presetId\":\"a\",\"worlds\":{\"x\":{\"completed\":false,\"highScore\":1,\"bestMedal\":\"Gold\"}}}")]
    [DataRow("{\"version\":1,\"interfaceColor\":\"Green\",\"presetId\":\"a\",\"worlds\":{\"x\":{\"completed\":true,\"highScore\":1,\"bestMedal\":\"2\"}}}")]
    public async Task Load_InvalidOrNewerSaveIsNotOverwritten(string original)
    {
        var storage = new MemoryStorage { Data = original };
        var store = new GameSaveStore(storage);
        Assert.IsNull(await store.LoadAsync());
        await store.SaveAsync(Save());
        Assert.AreEqual(original, storage.Data);
        Assert.AreEqual(0, storage.Writes);
    }

    [TestMethod]
    [DataRow(TouchLayout.Left)]
    [DataRow(TouchLayout.Right)]
    public async Task TouchLayout_RoundTripsIndependentlyOfPreset(TouchLayout layout)
    {
        var storage = new MemoryStorage();
        var store = new GameSaveStore(storage);
        await store.LoadAsync();
        await store.SaveAsync(Save() with { TouchLayout = layout });
        using var document = JsonDocument.Parse(storage.Data!);
        Assert.AreEqual(layout.ToString(), document.RootElement.GetProperty("touchLayout").GetString());
        var restored = await new GameSaveStore(storage).LoadAsync();
        Assert.IsNotNull(restored);
        Assert.AreEqual(layout, restored.TouchLayout);
        Assert.AreEqual("retro-id", restored.PresetId);
        Assert.AreEqual(new SavedWorldProgress(true, 50, WorldCompletionRating.Silver), restored.Worlds["World"]);
    }

    [TestMethod]
    public async Task TouchLayout_LegacySaveDefaultsToLeft()
    {
        var storage = new MemoryStorage
        {
            Data = "{\"version\":1,\"interfaceColor\":\"Green\",\"presetId\":\"a\",\"worlds\":{}}",
        };
        var restored = await new GameSaveStore(storage).LoadAsync();
        Assert.IsNotNull(restored);
        Assert.AreEqual(TouchLayout.Left, restored.TouchLayout);
    }

    [TestMethod]
    [DataRow("\"Middle\"")]
    [DataRow("\"right\"")]
    [DataRow("\"1\"")]
    [DataRow("1")]
    [DataRow("null")]
    public async Task TouchLayout_InvalidSaveIsProtected(string value)
    {
        var original = $"{{\"version\":1,\"interfaceColor\":\"Green\",\"presetId\":\"a\",\"worlds\":{{}},\"touchLayout\":{value}}}";
        var storage = new MemoryStorage { Data = original };
        var store = new GameSaveStore(storage);
        Assert.IsNull(await store.LoadAsync());
        await store.SaveAsync(Save());
        Assert.AreEqual(original, storage.Data);
        Assert.AreEqual(0, storage.Writes);
    }

    [TestMethod]
    public async Task TouchLayout_InvalidInMemoryValueIsRejected()
    {
        var storage = new MemoryStorage();
        var store = new GameSaveStore(storage);
        await store.LoadAsync();
        await Assert.ThrowsExactlyAsync<ArgumentOutOfRangeException>(() =>
            store.SaveAsync(Save() with { TouchLayout = (TouchLayout)99 }));
        Assert.AreEqual(0, storage.Writes);
    }

    [TestMethod]
    public async Task StorageFailures_DoNotOverwriteUnreadDataAndAllowLaterWriteRetry()
    {
        var unreadable = new MemoryStorage { Data = "existing", FailRead = true };
        var blockedStore = new GameSaveStore(unreadable);
        Assert.IsNull(await blockedStore.LoadAsync());
        unreadable.FailRead = false;
        await blockedStore.SaveAsync(Save());
        Assert.AreEqual("existing", unreadable.Data);

        var storage = new MemoryStorage { FailWrite = true };
        var store = new GameSaveStore(storage);
        await store.LoadAsync();
        await store.SaveAsync(Save());
        Assert.IsNull(storage.Data);
        storage.FailWrite = false;
        await store.SaveAsync(Save(100));
        Assert.AreEqual(100, (await new GameSaveStore(storage).LoadAsync())!.Worlds["World"].HighScore);
    }

    [TestMethod]
    public async Task Save_OrdersOverlappingWrites()
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var storage = new MemoryStorage { WriteGate = gate };
        var store = new GameSaveStore(storage);
        await store.LoadAsync();
        var first = store.SaveAsync(Save(50));
        await storage.WriteStarted.Task;
        var second = store.SaveAsync(Save(100));
        gate.SetResult();
        await Task.WhenAll(first, second);
        Assert.AreEqual(2, storage.Writes);
        Assert.AreEqual(100, (await new GameSaveStore(storage).LoadAsync())!.Worlds["World"].HighScore);
    }
}

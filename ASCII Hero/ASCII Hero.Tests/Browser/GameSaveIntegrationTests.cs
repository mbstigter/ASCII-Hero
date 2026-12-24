using System.Reflection;
using ASCII_Hero.Client.Game;
using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.Audio;
using ASCII_Hero.Client.Game.Browser;
using ASCII_Hero.Client.Game.Menu;
using ASCII_Hero.Client.Game.Storage;
using ASCII_Hero.Client.Game.World;
using Microsoft.JSInterop;

namespace ASCII_Hero.Tests.Browser;

[TestClass]
public sealed class GameSaveIntegrationTests
{
    private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;

    private sealed class MemoryStorage : IGameSaveStorage
    {
        public string? Data { get; set; }
        public int Writes { get; private set; }
        public TaskCompletionSource? WriteGate { get; set; }
        public Task<string?> ReadAsync() => Task.FromResult(Data);
        public async Task WriteAsync(string data)
        {
            Writes++;
            if (WriteGate is not null)
            {
                await WriteGate.Task;
            }
            Data = data;
        }
    }

    private sealed class CanvasModule : IJSObjectReference
    {
        public int Draws { get; private set; }
        public ValueTask<T> InvokeAsync<T>(string identifier, object?[]? args) => InvokeAsync<T>(identifier, CancellationToken.None, args);
        public ValueTask<T> InvokeAsync<T>(string identifier, CancellationToken cancellationToken, object?[]? args)
        {
            if (identifier == "drawFrame")
            {
                Draws++;
            }
            return ValueTask.FromResult(identifier == "initialize" ? (T)(object)new CellMetrics(16, 32) : default!);
        }
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class CanvasRuntime : IJSRuntime
    {
        public CanvasModule Module { get; } = new();
        public ValueTask<T> InvokeAsync<T>(string identifier, object?[]? args) => InvokeAsync<T>(identifier, CancellationToken.None, args);
        public ValueTask<T> InvokeAsync<T>(string identifier, CancellationToken cancellationToken, object?[]? args) =>
            ValueTask.FromResult((T)(object)Module);
    }

    private sealed class SilentSound : ISoundPlayer
    {
        public Task InitializeAsync(double masterVolume) => Task.CompletedTask;
        public Task SetSoundsAsync(SoundLibrary sounds) => Task.CompletedTask;
        public void Play(string soundName) { }
    }

    private static FieldInfo Field(string name) => typeof(GameLoop).GetField(name, PrivateInstance)!;
    private static MethodInfo Method(string name) => typeof(GameLoop).GetMethod(name, PrivateInstance)!;

    private static async Task<GameLoop> StartAsync(MemoryStorage storage, CanvasRuntime? runtime = null)
    {
        var loop = new GameLoop(new CanvasBridge(runtime ?? new CanvasRuntime()), new DiskAssetFileProvider(), new SilentSound(), new GameSaveStore(storage));
        await loop.StartAsync("canvas");
        return loop;
    }

    [TestMethod]
    public async Task Startup_RestoresProgressColorAndActivePreset()
    {
        var storage = new MemoryStorage();
        var writer = new GameSaveStore(storage);
        await writer.LoadAsync();
        await writer.SaveAsync(new GameSaveData("Amber", "Modern", new(StringComparer.Ordinal)
        {
            ["Parallax"] = new(true, 101, WorldCompletionRating.Silver),
            ["removed/world"] = new(true, 3, WorldCompletionRating.Bronze),
        }));

        var loop = await StartAsync(storage);
        var screen = (WorldSelectScreen)Field("_worldSelect").GetValue(loop)!;
        var input = (InputState)Field("_input").GetValue(loop)!;
        Assert.AreEqual((true, 101, WorldCompletionRating.Silver), screen.GetProgress("Parallax"));
        Assert.AreEqual("Modern", screen.SelectedPreset.Id);
        Assert.AreSame(screen.SelectedPreset, input.Preset);
        Assert.AreEqual("Amber", ((InterfaceColors)Field("_colors").GetValue(loop)!).ForegroundName);

        screen.Update(input, WorldSelectScreen.IntroDurationSeconds);
        loop.OnKeyDown("PageDown");
        await (Task)Method("OnWorldSelectingFrameAsync").Invoke(loop, [0.1])!;
        var restored = await new GameSaveStore(storage).LoadAsync();
        Assert.IsNotNull(restored);
        Assert.AreEqual("Red", restored.InterfaceColor);
        Assert.AreEqual("Modern", restored.PresetId);
        Assert.AreEqual(new SavedWorldProgress(true, 3, WorldCompletionRating.Bronze), restored.Worlds["removed/world"]);
    }

    [TestMethod]
    public async Task PresetChange_SavesStableIdAndRestoresActiveBindings()
    {
        var storage = new MemoryStorage();
        var loop = await StartAsync(storage);
        var screen = (WorldSelectScreen)Field("_worldSelect").GetValue(loop)!;
        var input = (InputState)Field("_input").GetValue(loop)!;
        screen.Update(input, WorldSelectScreen.IntroDurationSeconds);
        loop.OnKeyDown("ArrowDown");
        await (Task)Method("OnWorldSelectingFrameAsync").Invoke(loop, [0.1])!;
        Assert.AreEqual("Modern", screen.SelectedPreset.Id);
        Assert.AreEqual(1, storage.Writes);
        var saved = (await new GameSaveStore(storage).LoadAsync())!;
        Assert.AreEqual("Modern", saved.PresetId);

        var reloaded = await StartAsync(storage);
        var restoredInput = (InputState)Field("_input").GetValue(reloaded)!;
        var restoredScreen = (WorldSelectScreen)Field("_worldSelect").GetValue(reloaded)!;
        Assert.AreEqual("Modern", restoredScreen.SelectedPreset.Id);
        Assert.AreSame(restoredScreen.SelectedPreset, restoredInput.Preset);
        restoredInput.KeyDown("KeyJ");
        Assert.IsTrue(restoredInput.IsAction1KeyDown);
    }

    [TestMethod]
    public async Task Startup_MissingPreferencesUseDefaultsWithoutErasingSavedIdentifiers()
    {
        var storage = new MemoryStorage();
        var writer = new GameSaveStore(storage);
        await writer.LoadAsync();
        await writer.SaveAsync(new GameSaveData("RemovedColor", "RemovedPreset", []));
        var loop = await StartAsync(storage);
        var screen = (WorldSelectScreen)Field("_worldSelect").GetValue(loop)!;
        var input = (InputState)Field("_input").GetValue(loop)!;
        Assert.AreEqual("Retro", screen.SelectedPreset.Id);
        Assert.AreSame(screen.SelectedPreset, input.Preset);
        Assert.AreEqual("Green", ((InterfaceColors)Field("_colors").GetValue(loop)!).ForegroundName);
        await (Task)Method("SaveProgressAsync").Invoke(loop, [])!;
        var saved = (await new GameSaveStore(storage).LoadAsync())!;
        Assert.AreEqual("RemovedColor", saved.InterfaceColor);
        Assert.AreEqual("RemovedPreset", saved.PresetId);

        screen.Update(input, WorldSelectScreen.IntroDurationSeconds);
        loop.OnKeyDown("ArrowDown");
        await (Task)Method("OnWorldSelectingFrameAsync").Invoke(loop, [0.1])!;
        saved = (await new GameSaveStore(storage).LoadAsync())!;
        Assert.AreEqual("RemovedColor", saved.InterfaceColor);
        Assert.AreEqual("Modern", saved.PresetId);
    }

    [TestMethod]
    [DataRow("WorldComplete")]
    [DataRow("GameOver")]
    [DataRow("TimeUp")]
    public async Task Endings_SaveProgress(string outcome)
    {
        var storage = new MemoryStorage();
        var loop = await StartAsync(storage);
        await (Task)Method("LoadWorldAsync").Invoke(loop, ["Parallax"])!;
        var world = (World2D)Field("_world").GetValue(loop)!;
        world.Player.Score = 50;
        if (outcome == "TimeUp")
        {
            world.Timer!.Advance(world.Timer.RemainingSeconds);
        }
        else
        {
            world.PendingTransition = outcome == "WorldComplete" ? PendingTransition.WorldEnd : PendingTransition.Death;
            world.Player.Lives = 0;
        }
        await (Task)Method("OnPlayingFrameAsync").Invoke(loop, [2.0])!;
        Assert.AreEqual(outcome, Field("_mode").GetValue(loop)!.ToString());
        var saved = (await new GameSaveStore(storage).LoadAsync())!;
        Assert.AreEqual(new SavedWorldProgress(outcome == "WorldComplete", 50,
            outcome == "WorldComplete" ? WorldCompletionRating.Silver : WorldCompletionRating.None), saved.Worlds["Parallax"]);
        Assert.AreEqual(1, storage.Writes);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task StopDuringSave_DoesNotDrawAnotherFrame(bool timeUp)
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var storage = new MemoryStorage { WriteGate = gate };
        var runtime = new CanvasRuntime();
        var loop = await StartAsync(storage, runtime);
        Task frame;
        if (timeUp)
        {
            await (Task)Method("LoadWorldAsync").Invoke(loop, ["Parallax"])!;
            var world = (World2D)Field("_world").GetValue(loop)!;
            world.Timer!.Advance(world.Timer.RemainingSeconds);
            frame = (Task)Method("OnPlayingFrameAsync").Invoke(loop, [0.1])!;
        }
        else
        {
            var screen = (WorldSelectScreen)Field("_worldSelect").GetValue(loop)!;
            var input = (InputState)Field("_input").GetValue(loop)!;
            screen.Update(input, WorldSelectScreen.IntroDurationSeconds);
            loop.OnKeyDown("PageDown");
            frame = (Task)Method("OnWorldSelectingFrameAsync").Invoke(loop, [0.1])!;
        }

        Assert.AreEqual(1, storage.Writes);
        Assert.IsFalse(frame.IsCompleted);
        loop.Stop();
        gate.SetResult();
        await frame;
        Assert.IsNotNull(storage.Data);
        Assert.AreEqual(0, runtime.Module.Draws);
    }

    [TestMethod]
    public async Task ConfirmExit_DoesNotSaveRun()
    {
        var storage = new MemoryStorage();
        var loop = await StartAsync(storage);
        await (Task)Method("LoadWorldAsync").Invoke(loop, ["Parallax"])!;
        var world = (World2D)Field("_world").GetValue(loop)!;
        world.Player.Score = 500;
        loop.OnKeyDown("Escape");
        await (Task)Method("OnPlayingFrameAsync").Invoke(loop, [0.0])!;
        loop.OnKeyUp("Escape");
        await (Task)Method("OnConfirmExitFrameAsync").Invoke(loop, [0.0])!;
        loop.OnKeyDown("Enter");
        await (Task)Method("OnConfirmExitFrameAsync").Invoke(loop, [0.0])!;
        Assert.AreEqual("WorldSelecting", Field("_mode").GetValue(loop)!.ToString());
        Assert.AreEqual(0, storage.Writes);
        Assert.IsNull(storage.Data);
    }
}

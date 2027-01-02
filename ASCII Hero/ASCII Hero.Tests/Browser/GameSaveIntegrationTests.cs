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
        public List<(string Layout, Dictionary<string, string> Codes)> TouchConfigurations { get; } = [];
        public ValueTask<T> InvokeAsync<T>(string identifier, object?[]? args) => InvokeAsync<T>(identifier, CancellationToken.None, args);
        public ValueTask<T> InvokeAsync<T>(string identifier, CancellationToken cancellationToken, object?[]? args)
        {
            if (identifier == "drawFrame")
            {
                Draws++;
            }
            if (identifier == "configureTouchControls")
            {
                var codes = args![0]!.GetType().GetProperties().ToDictionary(
                    property => property.Name, property => (string)property.GetValue(args[0])!);
                TouchConfigurations.Add(((string)args[1]!, codes));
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
        public bool Initialized { get; private set; }
        public Action? OnInitialize { get; init; }
        public Task InitializeAsync(double masterVolume)
        {
            Initialized = true;
            OnInitialize?.Invoke();
            return Task.CompletedTask;
        }
        public Task SetSoundsAsync(SoundLibrary sounds) => Task.CompletedTask;
        public void Play(string soundName) { }
    }

    private sealed class AudioStartupAssets(SilentSound sound) : IAssetFileProvider
    {
        private readonly DiskAssetFileProvider _disk = new();
        public List<string> Requests { get; } = [];
        public Task<string?> TryReadTextAsync(string relativePath)
        {
            Requests.Add(relativePath);
            if (relativePath != "Assets/Global/Settings.ini")
            {
                Assert.IsTrue(sound.Initialized, "Audio must initialize before catalog and interface assets load.");
            }
            return _disk.TryReadTextAsync(relativePath);
        }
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
    public async Task Startup_InitializesAudioBeforeCatalogAndInterfaceAssets()
    {
        var sound = new SilentSound();
        var assets = new AudioStartupAssets(sound);
        var loop = new GameLoop(new CanvasBridge(new CanvasRuntime()), assets, sound);
        await loop.StartAsync("canvas");
        Assert.IsTrue(sound.Initialized);
        Assert.AreEqual("Assets/Global/Settings.ini", assets.Requests[0]);
        Assert.IsGreaterThan(1, assets.Requests.Count);
    }

    [TestMethod]
    public async Task Startup_StoppedDuringAudioInitializationDoesNotLoadFurtherAssets()
    {
        GameLoop? loop = null;
        var sound = new SilentSound { OnInitialize = () => loop!.Stop() };
        var assets = new AudioStartupAssets(sound);
        loop = new GameLoop(new CanvasBridge(new CanvasRuntime()), assets, sound);
        await loop.StartAsync("canvas");
        Assert.HasCount(1, assets.Requests);
        Assert.AreEqual("Assets/Global/Settings.ini", assets.Requests.Single());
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
    public async Task TouchControls_StartupAndPresetChangesSendActiveCodes()
    {
        var storage = new MemoryStorage();
        var runtime = new CanvasRuntime();
        var loop = await StartAsync(storage, runtime);
        var screen = (WorldSelectScreen)Field("_worldSelect").GetValue(loop)!;
        var input = (InputState)Field("_input").GetValue(loop)!;
        void AssertConfiguration(KeyBindingsPreset preset)
        {
            var (layout, codes) = runtime.Module.TouchConfigurations[^1];
            Assert.AreEqual("Left", layout);
            Assert.HasCount(8, codes);
            Assert.AreEqual(preset.Jump.Code, codes["Jump"]);
            Assert.AreEqual(preset.MoveLeft.Code, codes["MoveLeft"]);
            Assert.AreEqual(preset.MoveRight.Code, codes["MoveRight"]);
            Assert.AreEqual(preset.MoveUp.Code, codes["MoveUp"]);
            Assert.AreEqual(preset.MoveDown.Code, codes["MoveDown"]);
            Assert.AreEqual(preset.Action1.Code, codes["Action1"]);
            Assert.AreEqual(preset.Action2.Code, codes["Action2"]);
            Assert.AreEqual(preset.GearWheel.Code, codes["GearWheel"]);
        }
        Assert.HasCount(1, runtime.Module.TouchConfigurations);
        AssertConfiguration(screen.SelectedPreset);
        screen.Update(input, WorldSelectScreen.IntroDurationSeconds);
        loop.OnKeyDown("ArrowDown");
        await (Task)Method("OnWorldSelectingFrameAsync").Invoke(loop, [0.1])!;
        Assert.HasCount(2, runtime.Module.TouchConfigurations);
        AssertConfiguration(screen.SelectedPreset);
        Assert.AreEqual("Modern", screen.SelectedPreset.Id);
    }

    [TestMethod]
    public async Task TouchLayout_FlipPersistsRestoresAndLeavesBindingsUnchanged()
    {
        var storage = new MemoryStorage();
        var runtime = new CanvasRuntime();
        var loop = await StartAsync(storage, runtime);
        var input = (InputState)Field("_input").GetValue(loop)!;
        var originalPreset = input.Preset;
        loop.OnKeyDown(originalPreset.MoveLeft.Code);
        await loop.ToggleTouchLayout();
        Assert.AreSame(originalPreset, input.Preset);
        Assert.IsTrue(input.IsLeftKeyDown);
        Assert.AreEqual("Right", runtime.Module.TouchConfigurations[^1].Layout);
        var saved = await new GameSaveStore(storage).LoadAsync();
        Assert.IsNotNull(saved);
        Assert.AreEqual(TouchLayout.Right, saved.TouchLayout);
        var reloadedRuntime = new CanvasRuntime();
        var reloaded = await StartAsync(storage, reloadedRuntime);
        Assert.AreEqual("Right", reloadedRuntime.Module.TouchConfigurations.Single().Layout);
        await reloaded.ToggleTouchLayout();
        Assert.AreEqual(TouchLayout.Left, (await new GameSaveStore(storage).LoadAsync())!.TouchLayout);
        reloaded.Stop();
        await reloaded.ToggleTouchLayout();
        Assert.AreEqual(2, storage.Writes);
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

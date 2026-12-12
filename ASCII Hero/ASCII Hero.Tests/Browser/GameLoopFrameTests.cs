using System.Reflection;
using ASCII_Hero.Client.Game;
using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.Audio;
using ASCII_Hero.Client.Game.Browser;
using ASCII_Hero.Client.Game.Menu;
using ASCII_Hero.Client.Game.Rendering;
using ASCII_Hero.Client.Game.World;
using Microsoft.JSInterop;

namespace ASCII_Hero.Tests.Browser;

[TestClass]
public sealed class GameLoopFrameTests
{
    private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;

    private sealed class RecordingCanvas : IJSObjectReference
    {
        public object?[] Arguments { get; private set; } = [];

        public ValueTask<T> InvokeAsync<T>(string identifier, object?[]? args) => InvokeAsync<T>(identifier, CancellationToken.None, args);

        public ValueTask<T> InvokeAsync<T>(string identifier, CancellationToken cancellationToken, object?[]? args)
        {
            if (identifier == "drawFrame") Arguments = args!;
            return ValueTask.FromResult(default(T)!);
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class SilentSound : ISoundPlayer
    {
        public List<string> Played { get; } = [];
        public Task InitializeAsync(double masterVolume) => Task.CompletedTask;
        public Task SetSoundsAsync(SoundLibrary sounds) => Task.CompletedTask;
        public void Play(string soundName) => Played.Add(soundName);
    }

    private static FieldInfo Field(string name) => typeof(GameLoop).GetField(name, PrivateInstance)!;
    private static MethodInfo Method(string name) => typeof(GameLoop).GetMethod(name, PrivateInstance)!;

    private static async Task<(GameLoop Loop, RecordingCanvas Canvas)> CreateLoopAsync(string worldName, SilentSound? sound = null)
    {
        var canvas = new RecordingCanvas();
        var bridge = new CanvasBridge(null!);
        typeof(CanvasBridge).GetField("_module", PrivateInstance)!.SetValue(bridge, canvas);
        var loop = new GameLoop(bridge, new DiskAssetFileProvider(), sound ?? new SilentSound());
        Method("ApplyCellMetrics").Invoke(loop, [new CellMetrics(16, 32), 80, 25]);
        Method("ApplyInterfaceColors").Invoke(loop, [InterfaceColors.Fallback]);
        await (Task)Method("LoadWorldAsync").Invoke(loop, [worldName])!;
        Field("_worldSelect").SetValue(loop, new WorldSelectScreen([], 1));
        var mode = Field("_mode");
        mode.SetValue(loop, Enum.Parse(mode.FieldType, "Playing"));
        return (loop, canvas);
    }

    // Lighting crosses the interop boundary as CanvasBridge's private, flattened LightingArrays
    // (see its own doc comment), not as a LightingFrame, so rectangle presence is checked via the
    // flattened Xs array rather than casting to the public type.
    [TestMethod]
    public async Task LitWorld_SendsFlattenedLightingRectanglesToTheCanvas()
    {
        var (loop, canvas) = await CreateLoopAsync("Throwables");
        await loop.OnFrame(0.016, 1000);

        var lighting = canvas.Arguments[10];
        Assert.IsNotNull(lighting);
        var xs = (Array)lighting.GetType().GetProperty("Xs")!.GetValue(lighting)!;
        Assert.IsNotEmpty(xs);
        Assert.IsGreaterThan(0, (int)canvas.Arguments[11]!);
    }

    [TestMethod]
    public async Task Fps_UsesElapsedTimeBetweenAcceptedFramesRatherThanDroppedCallbacks()
    {
        var (loop, _) = await CreateLoopAsync("Amiga");
        await loop.OnFrame(0.1, 1000);
        await loop.OnFrame(0.1, 1100);
        Assert.AreEqual(10.0, (double)Field("_smoothedFps").GetValue(loop)!, 1e-9);
        Field("_isProcessingFrame").SetValue(loop, true);
        await loop.OnFrame(0.05, 1150);
        Field("_isProcessingFrame").SetValue(loop, false);
        await loop.OnFrame(0.05, 1200);
        Assert.AreEqual(10.0, (double)Field("_smoothedFps").GetValue(loop)!, 1e-9);
    }

    [TestMethod]
    public async Task ExpiredTimer_OpensBlueTimeUpWithoutTakingALifeAndConfirmsToSelection()
    {
        var (loop, _) = await CreateLoopAsync("Parallax");
        var colors = await InterfaceColors.LoadAsync(new DiskAssetFileProvider());
        Method("ApplyInterfaceColors").Invoke(loop, [colors]);
        var world = (World2D)Field("_world").GetValue(loop)!;
        Assert.IsNotNull(world.Timer);
        world.Timer.Advance(64.99);
        var position = world.Player.Position;
        var lives = world.Player.Lives;
        var input = (InputState)Field("_input").GetValue(loop)!;
        input.KeyDown("Enter");

        await loop.OnFrame(0.02, 1000);
        Assert.AreEqual("TimeUp", Field("_mode").GetValue(loop)!.ToString());
        Assert.AreEqual(lives, world.Player.Lives);
        Assert.AreEqual(position, world.Player.Position);
        Assert.AreEqual("00:00", world.Timer.DisplayTime);
        Field("_endScreenElapsedSeconds").SetValue(loop, 1.0);
        var glyphs = new List<Glyph>();
        Method("AddEndScreenMessage").Invoke(loop, [glyphs, new LightingFrame()]);
        Assert.AreEqual(" Time's Up! ", new string([.. glyphs.TakeLast(12).Select(glyph => glyph.Character)]));
        Assert.IsTrue(glyphs.TakeLast(12).All(glyph => glyph.ForeColor == colors.Blue.Normal));
        Assert.IsTrue(glyphs.Take(glyphs.Count - 12).All(glyph => glyph.ForeColor == UIRenderer.GlowColor(1, colors.Blue.Dark, colors.Blue.Normal, colors.Blue.Light)));

        await loop.OnFrame(0.1, 1100);
        Assert.AreEqual("TimeUp", Field("_mode").GetValue(loop)!.ToString());
        input.KeyUp("Enter");
        await loop.OnFrame(0.1, 1200);
        input.KeyDown("Enter");
        await loop.OnFrame(0.1, 1300);
        Assert.AreEqual("WorldSelecting", Field("_mode").GetValue(loop)!.ToString());
    }

    [TestMethod]
    public async Task WorldEndAlreadyReached_StopsTimerDuringCompletionEffect()
    {
        var (loop, _) = await CreateLoopAsync("Parallax");
        var world = (World2D)Field("_world").GetValue(loop)!;
        Assert.IsNotNull(world.Timer);
        world.Timer.Advance(64.75);
        world.PendingTransition = PendingTransition.WorldEnd;
        Field("_pendingTransitionElapsedSeconds").SetValue(loop, 1.0);
        await (Task)Method("OnPlayingFrameAsync").Invoke(loop, [1.0])!;
        Assert.AreEqual(0.25, world.Timer.RemainingSeconds);
        Assert.AreEqual("WorldComplete", Field("_mode").GetValue(loop)!.ToString());
    }

    [TestMethod]
    [DataRow("ConfirmExit")]
    [DataRow("GearRing")]
    public async Task PausedModes_DoNotSpendTimer(string modeName)
    {
        var (loop, _) = await CreateLoopAsync("Parallax");
        var timer = (WorldTimer)Field("_worldTimer").GetValue(loop)!;
        if (modeName == "GearRing")
        {
            var world = (World2D)Field("_world").GetValue(loop)!;
            var input = (InputState)Field("_input").GetValue(loop)!;
            input.KeyDown("Tab");
            ((GearRingScreen)Field("_gearRing").GetValue(loop)!).Open(world.Player.Gear, world.Player.SelectedGear, input);
        }
        var mode = Field("_mode");
        mode.SetValue(loop, Enum.Parse(mode.FieldType, modeName));
        await loop.OnFrame(0.1, 1000);
        Assert.AreEqual(65.0, timer.RemainingSeconds);
    }

    [TestMethod]
    public async Task DeathAndWorldSwitch_KeepTheRunCountdown()
    {
        var (loop, _) = await CreateLoopAsync("Parallax");
        var world = (World2D)Field("_world").GetValue(loop)!;
        var timer = (WorldTimer)Field("_worldTimer").GetValue(loop)!;
        world.PendingTransition = PendingTransition.Death;
        Field("_pendingTransitionElapsedSeconds").SetValue(loop, 1.0);
        await (Task)Method("OnPlayingFrameAsync").Invoke(loop, [1.0])!;
        Assert.AreEqual(64.0, timer.RemainingSeconds);
        Assert.AreEqual("Playing", Field("_mode").GetValue(loop)!.ToString());
        Assert.AreEqual(PendingTransition.None, world.PendingTransition);

        var target = await World2D.LoadAsync(new DiskAssetFileProvider(), "Enemies");
        Field("_world").SetValue(loop, target);
        Method("ResetForNewActiveWorld").Invoke(loop, null);
        Assert.AreSame(timer, Field("_worldTimer").GetValue(loop));
        await loop.OnFrame(0.1, 1000);
        Assert.AreEqual(63.9, timer.RemainingSeconds, 1e-9);
    }

    [TestMethod]
    public async Task TimerWarning_AlternatesAtHalfSecondsAndNeverTicksAtZero()
    {
        var sound = new SilentSound();
        var (loop, _) = await CreateLoopAsync("Parallax", sound);
        var timer = (WorldTimer)Field("_worldTimer").GetValue(loop)!;
        timer.Advance(54.75);
        await (Task)Method("OnPlayingFrameAsync").Invoke(loop, [0.1])!;
        Assert.IsEmpty(sound.Played.Where(name => name.StartsWith("Timer")));
        await (Task)Method("OnPlayingFrameAsync").Invoke(loop, [0.15])!;
        await (Task)Method("OnPlayingFrameAsync").Invoke(loop, [0.25])!;
        await (Task)Method("OnPlayingFrameAsync").Invoke(loop, [0.25])!;
        await (Task)Method("OnPlayingFrameAsync").Invoke(loop, [0.5])!;
        CollectionAssert.AreEqual(new[] { "TimerTick", "TimerTock", "TimerTick" },
            sound.Played.Where(name => name.StartsWith("Timer")).ToArray());

        timer.Advance(timer.RemainingSeconds - 0.1);
        sound.Played.Clear();
        await (Task)Method("OnPlayingFrameAsync").Invoke(loop, [0.1])!;
        Assert.AreEqual("TimeUp", Field("_mode").GetValue(loop)!.ToString());
        CollectionAssert.AreEqual(new[] { "GameOverWoosh" }, sound.Played.ToArray());
    }

    [TestMethod]
    public async Task TimerWarning_PausesAndStopsWhenWorldEndIsReached()
    {
        var sound = new SilentSound();
        var (loop, _) = await CreateLoopAsync("Parallax", sound);
        var world = (World2D)Field("_world").GetValue(loop)!;
        var timer = (WorldTimer)Field("_worldTimer").GetValue(loop)!;
        timer.Advance(55);
        await (Task)Method("OnPlayingFrameAsync").Invoke(loop, [0.01])!;
        CollectionAssert.AreEqual(new[] { "TimerTick" }, sound.Played.Where(name => name.StartsWith("Timer")).ToArray());
        var remaining = timer.RemainingSeconds;
        var mode = Field("_mode");
        mode.SetValue(loop, Enum.Parse(mode.FieldType, "ConfirmExit"));
        await loop.OnFrame(0.1, 1000);
        Assert.AreEqual(remaining, timer.RemainingSeconds);
        mode.SetValue(loop, Enum.Parse(mode.FieldType, "Playing"));
        await (Task)Method("OnPlayingFrameAsync").Invoke(loop, [0.1])!;
        Assert.HasCount(1, sound.Played.Where(name => name.StartsWith("Timer")));
        world.PendingTransition = PendingTransition.WorldEnd;
        await (Task)Method("OnPlayingFrameAsync").Invoke(loop, [1.0])!;
        Assert.HasCount(1, sound.Played.Where(name => name.StartsWith("Timer")));
    }

    [TestMethod]
    public async Task TimerWarning_ShortRunStartsImmediatelyAndLongFramesDoNotBurst()
    {
        var sound = new SilentSound();
        var (loop, _) = await CreateLoopAsync("Parallax", sound);
        Field("_worldTimer").SetValue(loop, new WorldTimer(5));
        await (Task)Method("OnPlayingFrameAsync").Invoke(loop, [0.01])!;
        await (Task)Method("OnPlayingFrameAsync").Invoke(loop, [1.5])!;
        CollectionAssert.AreEqual(new[] { "TimerTick", "TimerTock" },
            sound.Played.Where(name => name.StartsWith("Timer")).ToArray());
    }

    [TestMethod]
    public async Task TimerWarning_HasDistinctPlayableSoundDefinitions()
    {
        var sounds = await SoundLibrary.LoadAsync(new DiskAssetFileProvider(), "Parallax");
        var tick = Assert.ContainsSingle(sounds.Definitions.Where(sound => sound.Name == "TimerTick"));
        var tock = Assert.ContainsSingle(sounds.Definitions.Where(sound => sound.Name == "TimerTock"));
        Assert.IsGreaterThan(0, tick.Volume);
        Assert.IsGreaterThan(0, tock.Volume);
        Assert.IsGreaterThan(0, tick.DurationSeconds);
        Assert.IsGreaterThan(0, tock.DurationSeconds);
        Assert.AreNotEqual(tick.StartFrequency, tock.StartFrequency);
    }
}

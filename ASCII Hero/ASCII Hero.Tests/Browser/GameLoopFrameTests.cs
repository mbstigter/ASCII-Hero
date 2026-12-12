using System.Reflection;
using ASCII_Hero.Client.Game;
using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.Audio;
using ASCII_Hero.Client.Game.Browser;
using ASCII_Hero.Client.Game.Menu;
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
        public Task InitializeAsync(double masterVolume) => Task.CompletedTask;
        public Task SetSoundsAsync(SoundLibrary sounds) => Task.CompletedTask;
        public void Play(string soundName) { }
    }

    private static FieldInfo Field(string name) => typeof(GameLoop).GetField(name, PrivateInstance)!;
    private static MethodInfo Method(string name) => typeof(GameLoop).GetMethod(name, PrivateInstance)!;

    private static async Task<(GameLoop Loop, RecordingCanvas Canvas)> CreateLoopAsync(string worldName)
    {
        var canvas = new RecordingCanvas();
        var bridge = new CanvasBridge(null!);
        typeof(CanvasBridge).GetField("_module", PrivateInstance)!.SetValue(bridge, canvas);
        var loop = new GameLoop(bridge, new DiskAssetFileProvider(), new SilentSound());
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
}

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
    private static readonly string[] TickTockTick = ["TimerTick", "TimerTock", "TimerTick"];
    private static readonly string[] GameOverWoosh = ["GameOverWoosh"];
    private static readonly string[] Tick = ["TimerTick"];
    private static readonly string[] TickTock = ["TimerTick", "TimerTock"];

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

    private static async Task<(GameLoop Loop, RecordingCanvas Canvas)> CreateLoopAsync(string worldName, SilentSound? sound = null, IAssetFileProvider? provider = null)
    {
        var canvas = new RecordingCanvas();
        var bridge = new CanvasBridge(null!);
        typeof(CanvasBridge).GetField("_module", PrivateInstance)!.SetValue(bridge, canvas);
        var loop = new GameLoop(bridge, provider ?? new DiskAssetFileProvider(), sound ?? new SilentSound());
        Method("ApplyCellMetrics").Invoke(loop, [new CellMetrics(16, 32), 80, 25]);
        Method("ApplyInterfaceColors").Invoke(loop, [InterfaceColors.Fallback]);
        await (Task)Method("LoadWorldAsync").Invoke(loop, [worldName])!;
        Field("_worldSelect").SetValue(loop, new WorldSelectScreen([], 1));
        var mode = Field("_mode");
        mode.SetValue(loop, Enum.Parse(mode.FieldType, "Playing"));
        return (loop, canvas);
    }

    [TestMethod]
    public async Task WorldSelection_PageKeysApplyColorAndRedrawImmediately()
    {
        var sound = new SilentSound();
        var (loop, canvas) = await CreateLoopAsync("Parallax", sound);
        var colors = await InterfaceColors.LoadAsync(new DiskAssetFileProvider());
        Method("ApplyInterfaceColors").Invoke(loop, [colors]);
        var screen = (WorldSelectScreen)Field("_worldSelect").GetValue(loop)!;
        screen.Update(new InputState(), WorldSelectScreen.IntroDurationSeconds);
        var mode = Field("_mode");
        mode.SetValue(loop, Enum.Parse(mode.FieldType, "WorldSelecting"));

        loop.OnKeyDown("PageDown");
        await (Task)Method("OnWorldSelectingFrameAsync").Invoke(loop, [0.1])!;
        var selected = (InterfaceColors)Field("_colors").GetValue(loop)!;
        Assert.AreEqual("Amber", selected.ForegroundName);
        Assert.AreEqual(colors.Amber, selected.Interface);
        Assert.AreEqual(colors.Green, selected.Green);
        Assert.AreEqual(selected.Interface.Normal, ((UIFrame)Field("_hudBox").GetValue(loop)!).ForeColor);
        Assert.Contains(selected.Interface.Normal, (string[])canvas.Arguments[8]!);
        Assert.Contains("MenuMove", sound.Played);
        await (Task)Method("OnWorldSelectingFrameAsync").Invoke(loop, [0.1])!;
        Assert.AreEqual("Amber", ((InterfaceColors)Field("_colors").GetValue(loop)!).ForegroundName);
        loop.OnKeyUp("PageDown");
        loop.OnKeyDown("PageUp");
        await (Task)Method("OnWorldSelectingFrameAsync").Invoke(loop, [0.1])!;
        Assert.AreEqual("Green", ((InterfaceColors)Field("_colors").GetValue(loop)!).ForegroundName);
    }

    [TestMethod]
    public async Task RunEndings_RecordBestScoreAndZeroPointCompletion()
    {
        var (loop, _) = await CreateLoopAsync("Parallax");
        var world = (World2D)Field("_world").GetValue(loop)!;
        var screen = (WorldSelectScreen)Field("_worldSelect").GetValue(loop)!;
        var modeType = Field("_mode").FieldType;

        world.Player.Score = 42;
        Method("OpenEndScreen").Invoke(loop, [Enum.Parse(modeType, "GameOver")]);
        Assert.AreEqual((false, 42, WorldCompletionRating.None), screen.GetProgress("Parallax"));

        world.Player.Score = 0;
        Method("OpenEndScreen").Invoke(loop, [Enum.Parse(modeType, "WorldComplete")]);
        Assert.AreEqual((true, 42, WorldCompletionRating.None), screen.GetProgress("Parallax"));

        world.Player.Score = 70;
        Method("OpenEndScreen").Invoke(loop, [Enum.Parse(modeType, "TimeUp")]);
        Assert.AreEqual((true, 70, WorldCompletionRating.None), screen.GetProgress("Parallax"));

        world.Player.Score = 100;
        Field("_endScreenKeysReleased").SetValue(loop, true);
        loop.OnKeyDown("Enter");
        await (Task)Method("OnConfirmExitFrameAsync").Invoke(loop, [0.0])!;
        Assert.AreEqual((true, 70, WorldCompletionRating.None), screen.GetProgress("Parallax"));
        Assert.AreEqual("WorldSelecting", Field("_mode").GetValue(loop)!.ToString());
    }

    [TestMethod]
    [DataRow("WorldComplete")]
    [DataRow("GameOver")]
    [DataRow("TimeUp")]
    public async Task EndScreen_ShowsImprovedHighScoreOnlyForStrictImprovement(string mode)
    {
        var (loop, _) = await CreateLoopAsync("Parallax");
        var world = (World2D)Field("_world").GetValue(loop)!;
        var screen = (WorldSelectScreen)Field("_worldSelect").GetValue(loop)!;
        var modeType = Field("_mode").FieldType;
        screen.RecordRun("Parallax", 5, completed: false);

        foreach (var (score, expected) in new[] { (6, true), (6, false), (2, false), (0, false) })
        {
            world.Player.Score = score;
            Method("OpenEndScreen").Invoke(loop, [Enum.Parse(modeType, mode)]);
            Field("_endScreenElapsedSeconds").SetValue(loop, 1.0);
            var glyphs = new List<Glyph>();
            Method("AddEndScreenMessage").Invoke(loop, [glyphs, new LightingFrame()]);
            var text = new string([.. glyphs.Select(glyph => glyph.Character)]);
            Assert.AreEqual(expected, text.Contains("High score improved!", StringComparison.Ordinal), $"{mode}, score {score}");
        }
    }

    [TestMethod]
    [DataRow("WorldComplete")]
    [DataRow("GameOver")]
    [DataRow("TimeUp")]
    public async Task EndScreen_RequiresReleaseAfterDismissDelay(string mode)
    {
        var (loop, _) = await CreateLoopAsync("Parallax");
        var modeType = Field("_mode").FieldType;
        Method("OpenEndScreen").Invoke(loop, [Enum.Parse(modeType, mode)]);

        await (Task)Method("OnEndScreenFrameAsync").Invoke(loop, [0.5])!;
        loop.OnKeyDown("Space");
        await (Task)Method("OnEndScreenFrameAsync").Invoke(loop, [0.25])!;
        Assert.AreEqual(mode, Field("_mode").GetValue(loop)!.ToString());

        await (Task)Method("OnEndScreenFrameAsync").Invoke(loop, [0.25])!;
        Assert.AreEqual(mode, Field("_mode").GetValue(loop)!.ToString());
        loop.OnKeyUp("Space");
        await (Task)Method("OnEndScreenFrameAsync").Invoke(loop, [0.0])!;
        loop.OnKeyDown("Enter");
        await (Task)Method("OnEndScreenFrameAsync").Invoke(loop, [0.0])!;
        Assert.AreEqual("WorldSelecting", Field("_mode").GetValue(loop)!.ToString());
    }

    [TestMethod]
    public async Task ExitPrompt_DoesNotShowPreviousRunImprovement()
    {
        var (loop, _) = await CreateLoopAsync("Parallax");
        var world = (World2D)Field("_world").GetValue(loop)!;
        var mode = Field("_mode");
        world.Player.Score = 1;
        Method("OpenEndScreen").Invoke(loop, [Enum.Parse(mode.FieldType, "GameOver")]);
        mode.SetValue(loop, Enum.Parse(mode.FieldType, "ConfirmExit"));
        Field("_endScreenElapsedSeconds").SetValue(loop, 1.0);

        var glyphs = new List<Glyph>();
        Method("AddEndScreenMessage").Invoke(loop, [glyphs, new LightingFrame()]);
        var text = new string([.. glyphs.Select(glyph => glyph.Character)]);
        Assert.Contains("Exit Game?", text);
        Assert.DoesNotContain("High score improved!", text);
    }

    [TestMethod]
    public async Task ConfirmExit_LeavesPriorProgressUnchanged()
    {
        var (loop, _) = await CreateLoopAsync("Parallax");
        var world = (World2D)Field("_world").GetValue(loop)!;
        var screen = (WorldSelectScreen)Field("_worldSelect").GetValue(loop)!;
        screen.RecordRun("Parallax", 5, completed: true, medal: WorldCompletionRating.Bronze);
        world.Player.Score = 100;

        loop.OnKeyDown("Escape");
        await (Task)Method("OnPlayingFrameAsync").Invoke(loop, [0.0])!;
        Assert.AreEqual("ConfirmExit", Field("_mode").GetValue(loop)!.ToString());
        loop.OnKeyUp("Escape");
        await (Task)Method("OnConfirmExitFrameAsync").Invoke(loop, [0.0])!;
        loop.OnKeyDown("Enter");
        await (Task)Method("OnConfirmExitFrameAsync").Invoke(loop, [0.0])!;

        Assert.AreEqual("WorldSelecting", Field("_mode").GetValue(loop)!.ToString());
        Assert.AreEqual((true, 5, WorldCompletionRating.Bronze), screen.GetProgress("Parallax"));
    }

    [TestMethod]
    public async Task CancelExit_DoesNotRecordAnUnfinishedRun()
    {
        var (loop, _) = await CreateLoopAsync("Parallax");
        var world = (World2D)Field("_world").GetValue(loop)!;
        var screen = (WorldSelectScreen)Field("_worldSelect").GetValue(loop)!;
        world.Player.Score = 50;
        loop.OnKeyDown("Escape");

        await (Task)Method("OnConfirmExitFrameAsync").Invoke(loop, [0.0])!;

        Assert.AreEqual("Playing", Field("_mode").GetValue(loop)!.ToString());
        Assert.AreEqual((false, 0, WorldCompletionRating.None), screen.GetProgress("Parallax"));
    }

    [TestMethod]
    public async Task WorldCompletion_WithMedalAndImprovedScore_ShowsFooterBelowMedal()
    {
        var (loop, _) = await CreateLoopAsync("Parallax");
        var world = (World2D)Field("_world").GetValue(loop)!;
        var modeType = Field("_mode").FieldType;
        var sprite = await new SpriteLoader(new DiskAssetFileProvider()).LoadAsync("CompletionMedal", ["bronze", "silver", "gold"], worldName: null);
        Field("_completionMedalSprite").SetValue(loop, sprite);
        world.Player.Score = world.GoldScoreThreshold;
        Method("OpenEndScreen").Invoke(loop, [Enum.Parse(modeType, "WorldComplete")]);
        Field("_endScreenElapsedSeconds").SetValue(loop, 1.0);

        var glyphs = new List<Glyph>();
        Method("AddEndScreenMessage").Invoke(loop, [glyphs, new LightingFrame()]);
        var footer = glyphs.TakeLast(" High score improved! ".Length).ToArray();
        Assert.AreEqual(" High score improved! ", new string([.. footer.Select(glyph => glyph.Character)]));
        var footerY = footer[0].PixelY;
        Assert.IsTrue(glyphs.Any(glyph => glyph.PixelY < footerY - 32 && glyph.Character != ' '));
        Assert.AreEqual((true, world.GoldScoreThreshold, WorldCompletionRating.Gold),
            ((WorldSelectScreen)Field("_worldSelect").GetValue(loop)!).GetProgress("Parallax"));
    }

    [TestMethod]
    public async Task WorldCompletion_RecordsEarnedMedalSeparatelyFromFailedHighScore()
    {
        var (loop, _) = await CreateLoopAsync("Parallax");
        var world = (World2D)Field("_world").GetValue(loop)!;
        var screen = (WorldSelectScreen)Field("_worldSelect").GetValue(loop)!;
        var modeType = Field("_mode").FieldType;
        var sprite = await new SpriteLoader(new DiskAssetFileProvider()).LoadAsync("CompletionMedal", ["bronze", "silver", "gold"], worldName: null);
        Field("_completionMedalSprite").SetValue(loop, sprite);
        world.Player.Score = world.GoldScoreThreshold;
        Method("OpenEndScreen").Invoke(loop, [Enum.Parse(modeType, "GameOver")]);
        world.Player.Score = world.SilverScoreThreshold;
        Method("OpenEndScreen").Invoke(loop, [Enum.Parse(modeType, "WorldComplete")]);

        Assert.AreEqual((true, world.GoldScoreThreshold, WorldCompletionRating.Silver), screen.GetProgress("Parallax"));
    }

    private sealed class HiddenHudProvider : IAssetFileProvider
    {
        private readonly DiskAssetFileProvider _disk = new();

        public async Task<string?> TryReadTextAsync(string relativePath)
        {
            var content = await _disk.TryReadTextAsync(relativePath);
            return relativePath == "Assets/Worlds/Parallax/Parallax_settings.ini"
                ? content?.Replace("[World]", "[World]\nHUD = false", StringComparison.Ordinal)
                : content;
        }
    }

    [TestMethod]
    public async Task HudVisibility_GatesPlayerGearAndTimerWithoutDisablingGameplay()
    {
        var (visible, _) = await CreateLoopAsync("Parallax");
        var visibleGlyphs = new List<Glyph>();
        var visibleBackdrop = new LightingFrame();
        Method("AddHud").Invoke(visible, [visibleGlyphs, visibleBackdrop]);
        Assert.IsTrue(visibleGlyphs.Any(glyph => glyph.Character == 'L' && glyph.PixelX == 3 * 16));
        Assert.IsTrue(visibleGlyphs.Any(glyph => glyph.PixelX == 37 * 16 && glyph.PixelY == 32));
        Assert.IsTrue(visibleGlyphs.Any(glyph => glyph.PixelX == 72 * 16 && glyph.PixelY == 32));
        Assert.HasCount(3, visibleBackdrop.Rectangles);
        Assert.IsNotNull(((World2D)Field("_world").GetValue(visible)!).Player.SelectedGear);

        var sound = new SilentSound();
        var (hidden, _) = await CreateLoopAsync("Parallax", sound, new HiddenHudProvider());
        var world = (World2D)Field("_world").GetValue(hidden)!;
        Assert.IsFalse(world.ShowHud);
        var hiddenGlyphs = new List<Glyph>();
        var hiddenBackdrop = new LightingFrame();
        Method("AddHud").Invoke(hidden, [hiddenGlyphs, hiddenBackdrop]);
        Assert.IsEmpty(hiddenGlyphs);
        Assert.IsEmpty(hiddenBackdrop.Rectangles);

        Field("_showFpsOverlay").SetValue(hidden, true);
        Method("AddDebugOverlays").Invoke(hidden, [hiddenGlyphs, hiddenBackdrop]);
        Assert.IsNotEmpty(hiddenGlyphs);
        Assert.AreEqual(0, ((UILabel)Field("_fpsLabel").GetValue(hidden)!).Row);

        var timer = (WorldTimer)Field("_worldTimer").GetValue(hidden)!;
        timer.Advance(timer.RemainingSeconds - 10);
        await (Task)Method("OnPlayingFrameAsync").Invoke(hidden, [0.1])!;
        Assert.AreEqual(9.9, timer.RemainingSeconds, 1e-9);
        Assert.Contains("TimerTick", sound.Played);
        hidden.OnKeyDown("Tab");
        await (Task)Method("OnPlayingFrameAsync").Invoke(hidden, [0.1])!;
        Assert.AreEqual("Playing", Field("_mode").GetValue(hidden)!.ToString());
        Assert.AreEqual(9.8, timer.RemainingSeconds, 1e-9);
        Assert.DoesNotContain("GearRingOpenWoosh", sound.Played);
        hidden.OnKeyUp("Tab");
        timer.Advance(9.8);
        await (Task)Method("OnPlayingFrameAsync").Invoke(hidden, [0.1])!;
        Assert.AreEqual("TimeUp", Field("_mode").GetValue(hidden)!.ToString());
    }

    [TestMethod]
    public async Task DebugShortcuts_RequireUppercaseAndParallaxNameExpires()
    {
        var (loop, _) = await CreateLoopAsync("Parallax");
        var world = (World2D)Field("_world").GetValue(loop)!;
        var initialParallax = world.Parallax;

        loop.OnKeyDown("KeyF", "f");
        Method("UpdateOverlayToggles").Invoke(loop, [0.0]);
        Assert.IsFalse((bool)Field("_showFpsOverlay").GetValue(loop)!);
        loop.OnKeyUp("KeyF");
        Method("UpdateOverlayToggles").Invoke(loop, [0.0]);
        loop.OnKeyDown("KeyF", "F");
        Method("UpdateOverlayToggles").Invoke(loop, [0.0]);
        Assert.IsTrue((bool)Field("_showFpsOverlay").GetValue(loop)!);
        Method("UpdateOverlayToggles").Invoke(loop, [0.0]);
        Assert.IsTrue((bool)Field("_showFpsOverlay").GetValue(loop)!);
        loop.OnKeyUp("KeyF");
        Method("UpdateOverlayToggles").Invoke(loop, [0.0]);
        loop.OnKeyDown("KeyF", "F");
        Method("UpdateOverlayToggles").Invoke(loop, [0.0]);
        Assert.IsFalse((bool)Field("_showFpsOverlay").GetValue(loop)!);

        loop.OnKeyUp("KeyF");
        loop.OnKeyDown("KeyO", "o");
        Method("UpdateOverlayToggles").Invoke(loop, [0.0]);
        Assert.IsFalse((bool)Field("_showObjectCounterOverlay").GetValue(loop)!);
        loop.OnKeyUp("KeyO");
        Method("UpdateOverlayToggles").Invoke(loop, [0.0]);
        loop.OnKeyDown("KeyO", "O");
        Method("UpdateOverlayToggles").Invoke(loop, [0.0]);
        Assert.IsTrue((bool)Field("_showObjectCounterOverlay").GetValue(loop)!);

        loop.OnKeyUp("KeyO");
        loop.OnKeyDown("KeyP", "p");
        Method("UpdateOverlayToggles").Invoke(loop, [0.0]);
        Assert.AreSame(initialParallax, world.Parallax);
        Assert.AreEqual(0, (double)Field("_parallaxOverlayRemainingSeconds").GetValue(loop)!);

        loop.OnKeyUp("KeyP");
        Method("UpdateOverlayToggles").Invoke(loop, [0.0]);
        loop.OnKeyDown("KeyP", "P");
        Method("UpdateOverlayToggles").Invoke(loop, [0.0]);
        Assert.AreNotSame(initialParallax, world.Parallax);
        Assert.AreEqual(1.0, (double)Field("_parallaxOverlayRemainingSeconds").GetValue(loop)!);

        var parallaxName = world.Parallax!.Clip;
        var visibleGlyphs = new List<Glyph>();
        Method("AddDebugOverlays").Invoke(loop, [visibleGlyphs, new LightingFrame()]);
        Assert.Contains(parallaxName, new string([.. visibleGlyphs.Select(glyph => glyph.Character)]));

        Method("UpdateOverlayToggles").Invoke(loop, [0.9]);
        Assert.IsGreaterThan(0, (double)Field("_parallaxOverlayRemainingSeconds").GetValue(loop)!);
        Method("UpdateOverlayToggles").Invoke(loop, [0.1]);
        Assert.AreEqual(0, (double)Field("_parallaxOverlayRemainingSeconds").GetValue(loop)!);
        var expiredGlyphs = new List<Glyph>();
        Method("AddDebugOverlays").Invoke(loop, [expiredGlyphs, new LightingFrame()]);
        Assert.DoesNotContain(parallaxName, new string([.. expiredGlyphs.Select(glyph => glyph.Character)]));
    }

    [TestMethod]
    public async Task GearWheel_OpensWithHudAndPlayerAndGearSlots()
    {
        var (loop, _) = await CreateLoopAsync("Parallax");
        var world = (World2D)Field("_world").GetValue(loop)!;
        Assert.IsTrue(world.ShowHud);
        Assert.IsNotNull(world.Player.Sprite);
        Assert.IsNotEmpty(world.Player.Gear);
        loop.OnKeyDown("Tab");
        await (Task)Method("OnPlayingFrameAsync").Invoke(loop, [0.1])!;
        Assert.AreEqual("GearRing", Field("_mode").GetValue(loop)!.ToString());
    }

    [TestMethod]
    public async Task GearWheel_DoesNotOpenWithoutGearSlots()
    {
        var (loop, _) = await CreateLoopAsync("Parallax");
        var world = (World2D)Field("_world").GetValue(loop)!;
        world.Player.Gear.Clear();
        loop.OnKeyDown("Tab");
        await (Task)Method("OnPlayingFrameAsync").Invoke(loop, [0.1])!;
        Assert.AreEqual("Playing", Field("_mode").GetValue(loop)!.ToString());
    }

    private sealed class PlayerlessVisibleHudProvider : IAssetFileProvider
    {
        private readonly DiskAssetFileProvider _disk = new();

        public async Task<string?> TryReadTextAsync(string relativePath)
        {
            var content = await _disk.TryReadTextAsync(relativePath);
            return relativePath == "Assets/Worlds/_EasterEggs/Amiga/Amiga_settings.ini"
                ? content?.Replace("HUD = false", "HUD = true", StringComparison.Ordinal)
                : content;
        }
    }

    [TestMethod]
    public async Task PlayerlessWorld_WithHudEnabledStillOmitsPlayerAndGearBoxes()
    {
        var (loop, _) = await CreateLoopAsync("_EasterEggs/Amiga", provider: new PlayerlessVisibleHudProvider());
        var world = (World2D)Field("_world").GetValue(loop)!;
        Assert.IsTrue(world.ShowHud);
        Assert.IsNull(world.Player.Sprite);
        var glyphs = new List<Glyph>();
        var backdrop = new LightingFrame();
        Method("AddHud").Invoke(loop, [glyphs, backdrop]);
        Assert.IsEmpty(glyphs);
        Assert.IsEmpty(backdrop.Rectangles);
        Assert.IsNotEmpty(world.Player.Gear);
        loop.OnKeyDown("Tab");
        await (Task)Method("OnPlayingFrameAsync").Invoke(loop, [0.1])!;
        Assert.AreEqual("Playing", Field("_mode").GetValue(loop)!.ToString());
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
        var (loop, _) = await CreateLoopAsync("_EasterEggs/Amiga");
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
        world.Timer.Advance(world.Timer.RemainingSeconds - 0.01);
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
        world.Timer.Advance(world.Timer.RemainingSeconds - 0.25);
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
        var remaining = timer.RemainingSeconds;
        await loop.OnFrame(0.1, 1000);
        Assert.AreEqual(remaining, timer.RemainingSeconds);
    }

    [TestMethod]
    public async Task DeathAndWorldSwitch_KeepTheRunCountdown()
    {
        var (loop, _) = await CreateLoopAsync("Parallax");
        var world = (World2D)Field("_world").GetValue(loop)!;
        var timer = (WorldTimer)Field("_worldTimer").GetValue(loop)!;
        var initialRemaining = timer.RemainingSeconds;
        world.PendingTransition = PendingTransition.Death;
        Field("_pendingTransitionElapsedSeconds").SetValue(loop, 1.0);
        await (Task)Method("OnPlayingFrameAsync").Invoke(loop, [1.0])!;
        Assert.AreEqual(initialRemaining - 1.0, timer.RemainingSeconds);
        Assert.AreEqual("Playing", Field("_mode").GetValue(loop)!.ToString());
        Assert.AreEqual(PendingTransition.None, world.PendingTransition);

        var target = await World2D.LoadAsync(new DiskAssetFileProvider(), "Enemies");
        Field("_world").SetValue(loop, target);
        Method("ResetForNewActiveWorld").Invoke(loop, null);
        Assert.AreSame(timer, Field("_worldTimer").GetValue(loop));
        await loop.OnFrame(0.1, 1000);
        Assert.AreEqual(initialRemaining - 1.1, timer.RemainingSeconds, 1e-9);
    }

    [TestMethod]
    public async Task TimerWarning_AlternatesAtHalfSecondsAndNeverTicksAtZero()
    {
        var sound = new SilentSound();
        var (loop, _) = await CreateLoopAsync("Parallax", sound);
        var timer = (WorldTimer)Field("_worldTimer").GetValue(loop)!;
        timer.Advance(timer.RemainingSeconds - 10.25);
        await (Task)Method("OnPlayingFrameAsync").Invoke(loop, [0.1])!;
        Assert.IsEmpty(sound.Played.Where(name => name.StartsWith("Timer")));
        await (Task)Method("OnPlayingFrameAsync").Invoke(loop, [0.15])!;
        await (Task)Method("OnPlayingFrameAsync").Invoke(loop, [0.25])!;
        await (Task)Method("OnPlayingFrameAsync").Invoke(loop, [0.25])!;
        await (Task)Method("OnPlayingFrameAsync").Invoke(loop, [0.5])!;
        CollectionAssert.AreEqual(TickTockTick,
            sound.Played.Where(name => name.StartsWith("Timer")).ToArray());

        timer.Advance(timer.RemainingSeconds - 0.1);
        sound.Played.Clear();
        await (Task)Method("OnPlayingFrameAsync").Invoke(loop, [0.1])!;
        Assert.AreEqual("TimeUp", Field("_mode").GetValue(loop)!.ToString());
        CollectionAssert.AreEqual(GameOverWoosh, sound.Played.ToArray());
    }

    [TestMethod]
    public async Task TimerWarning_PausesAndStopsWhenWorldEndIsReached()
    {
        var sound = new SilentSound();
        var (loop, _) = await CreateLoopAsync("Parallax", sound);
        var world = (World2D)Field("_world").GetValue(loop)!;
        var timer = (WorldTimer)Field("_worldTimer").GetValue(loop)!;
        timer.Advance(timer.RemainingSeconds - 10);
        await (Task)Method("OnPlayingFrameAsync").Invoke(loop, [0.01])!;
        CollectionAssert.AreEqual(Tick, sound.Played.Where(name => name.StartsWith("Timer")).ToArray());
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
        CollectionAssert.AreEqual(TickTock,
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

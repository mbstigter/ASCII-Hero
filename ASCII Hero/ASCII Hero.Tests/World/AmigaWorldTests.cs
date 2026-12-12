using System.Reflection;
using ASCII_Hero.Client.Game;
using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.Audio;
using ASCII_Hero.Client.Game.Browser;
using ASCII_Hero.Client.Game.Physics;
using ASCII_Hero.Client.Game.Rendering;
using ASCII_Hero.Client.Game.World;
using Microsoft.JSInterop;

namespace ASCII_Hero.Tests.World;

[TestClass]
public sealed class AmigaWorldTests
{
    private static readonly char[] BallGlyphs = ['▀', '▄'];
    private static readonly char[] BallColors = ['L', 'K', '3', '2'];
    private static readonly string[] AllBorders = ["left", "right", "top", "bottom"];

    [TestMethod]
    public async Task Amiga_IsSelectablePlayerlessAndViewportSized()
    {
        var provider = new DiskAssetFileProvider();
        var names = await WorldCatalog.LoadWorldNamesAsync(provider);
        Assert.Contains("Amiga", names);
        var summary = await WorldCatalog.LoadAsync(provider, "Amiga");
        Assert.AreEqual("Amiga", summary.Title);
        var thumbnail = Assert.ContainsSingle(summary.ThumbnailFrames);
        Assert.AreEqual(16, thumbnail.Chars.GetLength(1));
        Assert.AreEqual(8, thumbnail.Chars.GetLength(0));
        summary.AdvanceThumbnailAnimation(1);
        Assert.AreSame(thumbnail, summary.CurrentThumbnailFrame);

        var world = await World2D.LoadAsync(provider, "Amiga");
        Assert.AreEqual(80, world.WidthCells);
        Assert.AreEqual(25, world.HeightCells);
        Assert.AreEqual("#244C9C", world.Palette.TryGetColor('H'));
        Assert.AreEqual(0.0, world.Gravity);
        Assert.AreEqual(0.0, world.Materials.Get("Air").Viscosity);
        Assert.IsNull(world.Player.Sprite);
        var ball = Assert.ContainsSingle(world.Objects);
        Assert.IsInstanceOfType<DynamicObject2D>(ball);
        Assert.AreSame<object>(ball, world.CameraTarget);
        Assert.AreEqual("AmigaBall", ball.Sprite.Name);
        Assert.AreEqual(new Vector2D(28, 14), ball.Size);
        Assert.AreEqual(new Vector2D(26, 5), ball.Position);
        Assert.AreEqual(new Vector2D(16, 6), ball.Velocity);
        Assert.IsFalse(ball.GravityAffected);
        Assert.AreEqual(1.0, ball.Restitution);
    }

    [TestMethod]
    public async Task AmigaThumbnail_IsSmallRoundIconWithFineSquareCheckers()
    {
        var summary = await WorldCatalog.LoadAsync(new DiskAssetFileProvider(), "Amiga");
        var thumbnail = Assert.ContainsSingle(summary.ThumbnailFrames);
        static char Pixel(int x, int y)
        {
            if (x < 0 || x >= 10 || y < 0 || y >= 10 ||
                Math.Pow(x + 0.5 - 5, 2) + Math.Pow(y + 0.5 - 5, 2) > 25)
            {
                return '.';
            }
            return (x / 2 + y / 2) % 2 == 0 ? 'L' : '3';
        }
        for (var y = 0; y < 8; y++)
        {
            for (var x = 0; x < 16; x++)
            {
                var upper = Pixel(x - 3, (y - 1) * 2);
                var lower = Pixel(x - 3, (y - 1) * 2 + 1);
                var character = upper != '.' ? '▀' : lower != '.' ? '▄' : '.';
                Assert.AreEqual(character, thumbnail.Chars[y, x], $"Character at ({x}, {y})");
                Assert.AreEqual(upper != '.' ? upper : lower, thumbnail.Fore[y, x], $"Foreground at ({x}, {y})");
                Assert.AreEqual(upper != '.' ? lower : '.', thumbnail.Back[y, x], $"Background at ({x}, {y})");
            }
        }
    }

    [TestMethod]
    public async Task AmigaBall_HalfBlocksHaveShadedRotatingCheckersAndAStableRoundSilhouette()
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "Amiga");
        var ball = Assert.ContainsSingle(world.Objects);
        var clip = ball.Clip;
        Assert.HasCount(12, clip.Frames);
        Assert.AreEqual(0.08, clip.FrameDurationSeconds);
        Assert.AreEqual(AnimationMode.Loop, clip.AnimationMode);
        var patterns = new HashSet<string>();
        var animation = new AnimationSystem();
        foreach (var frame in clip.Frames)
        {
            Assert.AreSame(frame, ball.Frame);
            Assert.AreEqual(28, frame.Width);
            Assert.AreEqual(14, frame.Height);
            var colors = new HashSet<char>();
            var glyphs = new HashSet<char>();
            for (var y = 0; y < frame.Height; y++)
            {
                for (var x = 0; x < frame.Width; x++)
                {
                    Assert.AreEqual(clip.Frames[0].Chars[y, x], frame.Chars[y, x]);
                    var nx = (x + 0.5 - 14) / 14;
                    bool Inside(int pixelY) => nx * nx + Math.Pow((pixelY + 0.5 - 14) / 14, 2) <= 1;
                    var upper = Inside(y * 2);
                    var lower = Inside(y * 2 + 1);
                    Assert.AreEqual(upper ? '▀' : lower ? '▄' : '.', frame.Chars[y, x]);
                    if (!upper && !lower)
                    {
                        Assert.AreEqual('.', frame.Fore[y, x]);
                        Assert.AreEqual('.', frame.Back[y, x]);
                        continue;
                    }
                    glyphs.Add(frame.Chars[y, x]);
                    Assert.IsTrue(frame.Fore[y, x] is 'L' or 'K' or '3' or '2');
                    colors.Add(frame.Fore[y, x]);
                    if (upper && lower)
                    {
                        Assert.IsTrue(frame.Back[y, x] is 'L' or 'K' or '3' or '2');
                        colors.Add(frame.Back[y, x]);
                    }
                    else
                    {
                        Assert.AreEqual('.', frame.Back[y, x]);
                    }
                }
            }
            CollectionAssert.AreEquivalent(BallGlyphs, glyphs.ToArray());
            CollectionAssert.AreEquivalent(BallColors, colors.ToArray());
            patterns.Add(new string([.. frame.Fore.Cast<char>(), .. frame.Back.Cast<char>()]));
            animation.Update(world, 0.08);
        }
        Assert.HasCount(12, patterns);
        Assert.AreSame(clip.Frames[0], ball.Frame);
    }

    [TestMethod]
    public async Task Amiga_BouncesOffAllFourBordersWithoutSlowingOrScrolling()
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "Amiga");
        var ball = Assert.ContainsSingle(world.Objects);
        var physics = new PhysicsSystem();
        var collision = new CollisionSystem();
        var animation = new AnimationSystem();
        var camera = new Camera();
        var input = new InputState();
        foreach (var key in new[] { "ArrowRight", "ArrowUp", "Space", "Tab", input.Preset.Action1.Code, input.Preset.Action2.Code })
        {
            input.KeyDown(key);
        }
        camera.SnapTo(ball.Position, ball.Size, worldWidthCells: 80, worldHeightCells: 25, viewportWidthCells: 80, viewportHeightCells: 25);
        var borders = new HashSet<string>();
        const double dt = 1.0 / 120;
        for (var step = 0; step < 7200; step++)
        {
            var previousVelocity = ball.Velocity;
            physics.Step(world, input, dt);
            collision.Resolve(world, dt);
            animation.Update(world, dt);
            world.ApplyPendingRemovals();
            camera.Follow(ball.Position, ball.Size, worldWidthCells: 80, worldHeightCells: 25, viewportWidthCells: 80, viewportHeightCells: 25, deltaSeconds: dt);
            Assert.AreEqual(16.0, Math.Abs(ball.Velocity.X), 1e-10);
            Assert.AreEqual(6.0, Math.Abs(ball.Velocity.Y), 1e-10);
            Assert.IsTrue(ball.Position.X >= 0 && ball.Position.X + ball.Size.X <= 80);
            Assert.IsTrue(ball.Position.Y >= 0 && ball.Position.Y + ball.Size.Y <= 25);
            Assert.AreEqual(Vector2D.Zero, camera.Position);
            if (Math.Sign(previousVelocity.X) != Math.Sign(ball.Velocity.X))
            {
                borders.Add(ball.Velocity.X > 0 ? "left" : "right");
                Assert.AreEqual(ball.Velocity.X > 0 ? 0.0 : 52.0, ball.Position.X);
            }
            if (Math.Sign(previousVelocity.Y) != Math.Sign(ball.Velocity.Y))
            {
                borders.Add(ball.Velocity.Y > 0 ? "top" : "bottom");
                Assert.AreEqual(ball.Velocity.Y > 0 ? 0.0 : 11.0, ball.Position.Y);
            }
        }
        CollectionAssert.AreEquivalent(AllBorders, borders.ToArray());
        Assert.AreSame(ball, Assert.ContainsSingle(world.Objects));
        Assert.AreEqual(PendingTransition.None, world.PendingTransition);
        Assert.IsEmpty(world.DrainPendingSounds());
    }

    private sealed class CameraOverrideProvider : IAssetFileProvider
    {
        private readonly DiskAssetFileProvider _disk = new();

        public async Task<string?> TryReadTextAsync(string relativePath)
        {
            var content = await _disk.TryReadTextAsync(relativePath);
            return relativePath.EndsWith("Amiga_objects.ini", StringComparison.Ordinal)
                ? content?.Replace("CameraTarget = true", "CameraTarget = false", StringComparison.Ordinal)
                : content;
        }
    }

    [TestMethod]
    public async Task PlayerlessWorld_WithoutCameraTargetIsRejected()
    {
        var error = await Assert.ThrowsExactlyAsync<FormatException>(() => World2D.LoadAsync(new CameraOverrideProvider(), "Amiga"));
        Assert.Contains("CameraTarget = true", error.Message);
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("Arrival")]
    public async Task PlayerlessWorld_RejectsPortalArrival(string? entry)
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "Amiga");
        var error = Assert.ThrowsExactly<FormatException>(() => world.EnterAt(entry));
        Assert.Contains("cannot receive a player through a portal", error.Message);
        Assert.IsNull(world.Player.Sprite);
        Assert.AreEqual(PendingTransition.None, world.PendingTransition);
        Assert.AreSame<object>(Assert.ContainsSingle(world.Objects), world.CameraTarget);
    }

    [TestMethod]
    public async Task ExistingPlayerWorld_KeepsItsPlayerAndDefaultCameraTarget()
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "PhysicsTest1");
        Assert.IsNotNull(world.Player.Sprite);
        Assert.Contains(world.Player, world.Objects);
        Assert.AreSame(world.Player, world.CameraTarget);
    }

    private sealed class RecordingCanvas : IJSObjectReference
    {
        public object?[] Arguments { get; private set; } = [];

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => InvokeAsync<TValue>(identifier, CancellationToken.None, args);

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
        {
            if (identifier != "dispose")
            {
                Assert.AreEqual("drawFrame", identifier);
                Arguments = args ?? [];
            }
            return ValueTask.FromResult(default(TValue)!);
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class RecordingSound : ISoundPlayer
    {
        public List<string> Played { get; } = [];
        public Task InitializeAsync(double masterVolume) => Task.CompletedTask;
        public Task SetSoundsAsync(SoundLibrary sounds) => Task.CompletedTask;
        public void Play(string soundName) => Played.Add(soundName);
    }

    [TestMethod]
    public async Task Amiga_PlayingFrameRendersOnlyWorldAndEscapeStillPausesAndResumes()
    {
        var canvas = new RecordingCanvas();
        var bridge = new CanvasBridge(null!);
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        typeof(CanvasBridge).GetField("_module", flags)!.SetValue(bridge, canvas);
        var sounds = new RecordingSound();
        var loop = new GameLoop(bridge, new DiskAssetFileProvider(), sounds);
        typeof(GameLoop).GetMethod("ApplyCellMetrics", flags)!.Invoke(loop, [new CellMetrics(16, 32), 80, 25]);
        typeof(GameLoop).GetMethod("ApplyInterfaceColors", flags)!.Invoke(loop, [InterfaceColors.Fallback]);
        await (Task)typeof(GameLoop).GetMethod("LoadWorldAsync", flags)!.Invoke(loop, ["Amiga"])!;
        var world = (World2D)typeof(GameLoop).GetField("_world", flags)!.GetValue(loop)!;
        var mode = typeof(GameLoop).GetField("_mode", flags)!;
        mode.SetValue(loop, Enum.Parse(mode.FieldType, "Playing"));
        var input = (InputState)typeof(GameLoop).GetField("_input", flags)!.GetValue(loop)!;
        var keys = new[] { "ArrowRight", "Space", "Tab", input.Preset.Action1.Code, input.Preset.Action2.Code };
        foreach (var key in keys)
        {
            loop.OnKeyDown(key);
        }
        await (Task)typeof(GameLoop).GetMethod("OnPlayingFrameAsync", flags)!.Invoke(loop, [0.1])!;
        Assert.AreEqual("Playing", mode.GetValue(loop)!.ToString());
        Assert.AreEqual(1280, canvas.Arguments[0]);
        Assert.AreEqual(800, canvas.Arguments[1]);
        Assert.AreEqual("#244C9C", canvas.Arguments[4]);
        var camera = (Camera)typeof(GameLoop).GetField("_camera", flags)!.GetValue(loop)!;
        var renderer = (WorldRenderer)typeof(GameLoop).GetField("_renderer", flags)!.GetValue(loop)!;
        var expected = renderer.BuildFrame(world, camera, 80, 25);
        Assert.AreEqual(new string([.. expected.Select(glyph => glyph.Character)]), canvas.Arguments[5]);
        CollectionAssert.AreEqual(expected.Select(glyph => glyph.ForeColor).ToArray(), (string[])canvas.Arguments[8]!);
        CollectionAssert.AreEqual(expected.Select(glyph => glyph.BackColor).ToArray(), (string?[])canvas.Arguments[9]!);
        Assert.AreEqual(expected.Count, canvas.Arguments[11]);
        Assert.IsNull(canvas.Arguments[12], "An empty lighting frame flattens to null across interop; see CanvasBridge.Flatten.");
        Assert.IsTrue(expected.Any(glyph => glyph.Character == '▀' && glyph.BackColor is not null));
        Assert.IsTrue(expected.Any(glyph => glyph.Character == '▄' && glyph.BackColor is null));

        foreach (var key in keys)
        {
            loop.OnKeyUp(key);
        }
        var ball = Assert.ContainsSingle(world.Objects);
        var position = ball.Position;
        loop.OnKeyDown("Escape");
        await (Task)typeof(GameLoop).GetMethod("OnPlayingFrameAsync", flags)!.Invoke(loop, [0.1])!;
        Assert.AreEqual("ConfirmExit", mode.GetValue(loop)!.ToString());
        Assert.AreEqual(position, ball.Position);
        Assert.HasCount(1, sounds.Played);
        loop.OnKeyUp("Escape");
        await (Task)typeof(GameLoop).GetMethod("OnConfirmExitFrameAsync", flags)!.Invoke(loop, [1.0])!;
        Assert.AreEqual(position, ball.Position);
        Assert.Contains("Exit Game?", (string)canvas.Arguments[5]!);
        Assert.DoesNotContain("Lives:", (string)canvas.Arguments[5]!);
        loop.OnKeyDown("Escape");
        await (Task)typeof(GameLoop).GetMethod("OnConfirmExitFrameAsync", flags)!.Invoke(loop, [0.1])!;
        Assert.AreEqual("Playing", mode.GetValue(loop)!.ToString());
        await (Task)typeof(GameLoop).GetMethod("OnPlayingFrameAsync", flags)!.Invoke(loop, [0.1])!;
        Assert.IsGreaterThan(position.X, ball.Position.X);
        await bridge.DisposeAsync();
    }
}

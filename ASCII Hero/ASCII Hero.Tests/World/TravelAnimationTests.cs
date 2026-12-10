using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.Browser;
using ASCII_Hero.Client.Game.Constants;
using ASCII_Hero.Client.Game.Physics;
using ASCII_Hero.Client.Game.World;

namespace ASCII_Hero.Tests.World;

/// <summary>
/// Travel-driven animation (<c>CellsPerFrame</c>): frames keep pace with distance travelled
/// relative to what the body moves against, instead of with time.
/// </summary>
[TestClass]
public sealed class TravelAnimationTests
{
    private const string Folder = "Assets/Global/Sprites/Thing";

    private sealed class MemoryAssetFileProvider(Dictionary<string, string> files) : IAssetFileProvider
    {
        public Task<string?> TryReadTextAsync(string relativePath) =>
            Task.FromResult(files.TryGetValue(relativePath, out var content) ? content : null);
    }

    private static Task<SpriteAsset> LoadAsync(string settings) =>
        new SpriteLoader(new MemoryAssetFileProvider(new Dictionary<string, string>
        {
            [$"{Folder}/Thing_settings.ini"] = settings,
            [$"{Folder}/Thing_run_right_characters.txt"] = "a\n//end\nb\n//end\nc",
            [$"{Folder}/Thing_run_up_characters.txt"] = "a\n//end\nb\n//end\nc",
            [$"{Folder}/Thing_spin_characters.txt"] = "a\n//end\nb\n//end\nc",
        })).LoadAsync("Thing", ["run_right", "run_up", "spin"], worldName: null);

    private static int FrameIndexOf(Body2D body) => body.Clip.Frames.ToList().IndexOf(body.Frame);

    [TestMethod]
    [DataRow("Once", 1, 0, 0)]
    [DataRow("Loop", 1, 0, 2)]
    [DataRow("PingPong", 1, 0, 1)]
    public async Task ReverseAnimation_PlaysEachModeFromLastFrame(string mode, int first, int second, int third)
    {
        var sprite = await LoadAsync($"[Animation]\nFrameDurationSeconds = 0.1\nMode = {mode}\nReverse = true");
        var clip = sprite.GetClip("spin");
        var body = new StaticObject2D();
        body.Spawn(sprite, "spin", clip.DefaultFrame, new Vector2D(0, 0));
        Assert.AreEqual(2, FrameIndexOf(body));
        body.AdvanceAnimation(0.1);
        Assert.AreEqual(first, FrameIndexOf(body));
        body.AdvanceAnimation(0.1);
        Assert.AreEqual(second, FrameIndexOf(body));
        body.AdvanceAnimation(0.1);
        Assert.AreEqual(third, FrameIndexOf(body));
    }

    [TestMethod]
    public async Task ReversePingPong_StartsBackwardFromMiddleAndBouncesAtEndpoints()
    {
        var sprite = await LoadAsync("[Animation]\nFrameDurationSeconds = 0.1\nMode = PingPong\nReverse = true\nDefaultFrame = 1");
        var body = new StaticObject2D();
        body.Spawn(sprite, "spin", sprite.GetClip("spin").DefaultFrame, new Vector2D(0, 0));
        body.AdvanceAnimation(0.1);
        Assert.AreEqual(0, FrameIndexOf(body));
        body.AdvanceAnimation(0.1);
        Assert.AreEqual(1, FrameIndexOf(body));
    }

    [TestMethod]
    public async Task ReverseSetting_InheritsAndCanBeOverridden()
    {
        var sprite = await LoadAsync("[Animation]\nReverse = true\n[Animation.spin]\nReverse = false");
        Assert.IsTrue(sprite.GetClip("run_right").Reverse);
        Assert.AreEqual(2, sprite.GetClip("run_right").DefaultFrame);
        Assert.IsFalse(sprite.GetClip("spin").Reverse);
        Assert.AreEqual(0, sprite.GetClip("spin").DefaultFrame);
    }

    [TestMethod]
    public async Task ReverseSetting_InvalidValueReportsAssetAndSection()
    {
        var error = await Assert.ThrowsExactlyAsync<FormatException>(() => LoadAsync("[Animation.spin]\nReverse = backwards"));
        Assert.Contains("Thing", error.Message);
        Assert.Contains("Animation.spin", error.Message);
        Assert.Contains("Reverse", error.Message);
    }

    [TestMethod]
    public async Task ReverseLoop_UsesDistanceForTravelDrivenClip()
    {
        var sprite = await LoadAsync("[Animation]\nCellsPerFrame = 1\nMode = Loop\nReverse = true");
        var belt = new StaticObject2D();
        belt.Spawn(sprite, "spin", sprite.GetClip("spin").DefaultFrame, new Vector2D(0, 0));
        belt.ConveyorVelocity = new Vector2D(2, 0);
        belt.AdvanceAnimation(0.5);
        Assert.AreEqual(1, FrameIndexOf(belt));
        belt.AdvanceAnimation(0.5);
        Assert.AreEqual(0, FrameIndexOf(belt));
        belt.AdvanceAnimation(0.5);
        Assert.AreEqual(2, FrameIndexOf(belt));
    }

    [TestMethod]
    public async Task ReverseEffect_StartsAtLastFrame()
    {
        var sprite = await LoadAsync("[Animation.spin]\nFrameDurationSeconds = 0.1\nMode = Once\nReverse = true");
        var effect = new EffectInstance2D();
        effect.Spawn(sprite, "spin", new Vector2D(0, 0));
        Assert.AreEqual(2, FrameIndexOf(effect));
        effect.AdvanceAnimation(0.1);
        Assert.AreEqual(1, FrameIndexOf(effect));
    }

    [TestMethod]
    public async Task Loader_ResolvesCellsPerFramePerClip_AndFacingFromSuffix()
    {
        var sprite = await LoadAsync("[Animation]\nCellsPerFrame = 2\n\n[Animation.run_up]\nCellsPerFrame = 0.5\n\n[Animation.spin]\nCellsPerFrame = -1");

        Assert.AreEqual(2.0, sprite.GetClip("run_right").CellsPerFrame);
        Assert.AreEqual(0.5, sprite.GetClip("run_up").CellsPerFrame);
        Assert.IsNull(sprite.GetClip("spin").CellsPerFrame, "A non-positive value means the clip is not travel-driven.");
        Assert.AreEqual(Facing.Right, sprite.GetClip("run_right").Facing);
        Assert.AreEqual(Facing.Up, sprite.GetClip("run_up").Facing);
        Assert.AreEqual(Facing.Idle, sprite.GetClip("spin").Facing);
    }

    [TestMethod]
    public async Task RunningSurface_StepsOncePerCellTheSurfaceRuns()
    {
        var sprite = await LoadAsync("[Animation]\nCellsPerFrame = 1\nFrameDurationSeconds = 0.05");
        var belt = new StaticObject2D();
        belt.Spawn(sprite, "run_right", frameIndex: 0, position: new Vector2D(0, 0));
        belt.ConveyorVelocity = new Vector2D(3, 0);

        belt.AdvanceAnimation(0.3);
        Assert.AreEqual(0, FrameIndexOf(belt), "0.9 cells run: not yet one step.");
        belt.AdvanceAnimation(0.05);
        Assert.AreEqual(1, FrameIndexOf(belt), "1.05 cells run: one step.");
        belt.AdvanceAnimation(1.0 / 3.0);
        Assert.AreEqual(2, FrameIndexOf(belt));
    }

    [TestMethod]
    public async Task TravelClip_WithoutTravelSource_FallsBackToFrameDuration()
    {
        var sprite = await LoadAsync("[Animation]\nCellsPerFrame = 1\nFrameDurationSeconds = 0.25");
        var still = new StaticObject2D();
        still.Spawn(sprite, "run_right", frameIndex: 0, position: new Vector2D(0, 0));

        Assert.IsNull(still.GetAnimationTravelVelocity());
        still.AdvanceAnimation(0.3);
        Assert.AreEqual(1, FrameIndexOf(still));
    }

    [TestMethod]
    public async Task MovingBody_StepsWithItsOwnTravelAlongTheClipAxis_AndHoldsWhenStopped()
    {
        var sprite = await LoadAsync("[Animation]\nCellsPerFrame = 2\nFrameDurationSeconds = 0.01");
        var walker = new DynamicObject2D();
        walker.Spawn(sprite, "run_right", frameIndex: 0, position: new Vector2D(0, 0), velocity: new Vector2D(0, 0));

        walker.AdvanceAnimation(10.0);
        Assert.AreEqual(0, FrameIndexOf(walker), "A stopped (e.g. blocked) body holds its frame.");

        walker.Velocity = new Vector2D(0, 50);
        walker.AdvanceAnimation(1.0);
        Assert.AreEqual(0, FrameIndexOf(walker), "Vertical travel does not drive a _right clip.");

        walker.Velocity = new Vector2D(-4, 0);
        walker.AdvanceAnimation(0.5);
        Assert.AreEqual(1, FrameIndexOf(walker), "2 cells travelled (either direction): one step.");
    }

    [TestMethod]
    public async Task MovingBody_InFlowingMedium_MeasuresTravelRelativeToTheFlow()
    {
        var sprite = await LoadAsync("[Animation]\nCellsPerFrame = 1");
        var floater = new DynamicObject2D();
        floater.Spawn(sprite, "run_right", frameIndex: 0, position: new Vector2D(0, 0), velocity: new Vector2D(12, 0));
        floater.CurrentFlow = new Vector2D(12, 0);

        floater.AdvanceAnimation(1.0);

        Assert.AreEqual(0, FrameIndexOf(floater), "Drifting along with the current is not travel of its own.");
    }

    [TestMethod]
    public async Task PlayerHangingStillOnRunningRope_HasNoTravelOfItsOwn()
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "RopesAndVines");
        var rope = world.Objects.OfType<StaticObject2D>().First(o => o.Sprite.Name == "Rope" && o.ConveyorVelocity.X > 0);
        var player = world.Player;
        var physics = new PhysicsSystem();
        var collision = new CollisionSystem();
        var input = new InputState();
        physics.Reset(input);

        player.Position = new Vector2D(rope.Position.X + 2, rope.Position.Y);
        player.Velocity = new Vector2D(0, 0);
        input.KeyDown("ArrowUp");
        for (var i = 0; i < 10; i++)
        {
            physics.Step(world, input, PhysicsConstants.FixedPhysicsStepSeconds);
            collision.Resolve(world, PhysicsConstants.FixedPhysicsStepSeconds);
        }
        input.KeyUp("ArrowUp");
        for (var i = 0; i < 30; i++)
        {
            physics.Step(world, input, PhysicsConstants.FixedPhysicsStepSeconds);
            collision.Resolve(world, PhysicsConstants.FixedPhysicsStepSeconds);
        }

        Assert.IsTrue(player.IsHanging, "The player should be hanging from the running rope.");
        Assert.AreEqual(rope.ConveyorVelocity.X, player.Velocity.X, 0.1, "The rope carries the player along.");
        Assert.AreEqual(0.0, player.GetAnimationTravelVelocity()!.Value.X, 0.1, "Being carried is not the player's own travel.");
    }

    [TestMethod]
    public async Task ShippedHangFrames_KeepPlayerBoundsAndGripAligned()
    {
        var sprite = await new SpriteLoader(new DiskAssetFileProvider()).LoadPlayerAsync(
            "Player", ["hang_idle", "hang_left", "hang_right"], worldName: null);
        foreach (var clipName in new[] { "hang_idle", "hang_left", "hang_right" })
        {
            var clip = sprite.GetClip(clipName);
            Assert.IsGreaterThan(1, clip.Frames.Count, clipName);
            foreach (var frame in clip.Frames)
            {
                Assert.AreEqual(3, frame.Width, clipName);
                Assert.AreEqual(3, frame.Height, clipName);
                Assert.AreNotEqual(' ', frame.Chars[0, 0], clipName);
                Assert.AreNotEqual(' ', frame.Chars[0, 2], clipName);
                Assert.AreEqual('|', frame.Chars[1, 1], clipName);
            }
        }
    }

    [TestMethod]
    [DataRow("horizontal", 0, 1)]
    [DataRow("vertical", 1, 0)]
    public async Task StationaryChain_ShinesWithoutConveyorMovement(string clipName, int secondRow, int secondColumn)
    {
        var sprite = await new SpriteLoader(new DiskAssetFileProvider()).LoadAsync("Chain", [clipName], worldName: null);
        var clip = sprite.GetClip(clipName);
        var chain = new StaticObject2D();
        chain.Spawn(sprite, clipName, frameIndex: 0, position: new Vector2D(0, 0));

        Assert.IsNull(clip.CellsPerFrame);
        Assert.IsNotNull(clip.FrameDurationSeconds);
        var frameDuration = clip.FrameDurationSeconds.Value;
        Assert.HasCount(2, clip.Frames);
        Assert.AreEqual('U', chain.Frame.Fore[0, 0]);
        Assert.AreEqual('V', chain.Frame.Fore[secondRow, secondColumn]);
        chain.AdvanceAnimation(frameDuration);
        Assert.AreEqual('V', chain.Frame.Fore[0, 0]);
        Assert.AreEqual('U', chain.Frame.Fore[secondRow, secondColumn]);
        chain.AdvanceAnimation(frameDuration);
        Assert.AreSame(clip.Frames[0], chain.Frame);
    }

    [TestMethod]
    public async Task ShippedMovingClips_AreTravelDriven()
    {
        var loader = new SpriteLoader(new DiskAssetFileProvider());
        var expectations = new (string Asset, string[] Clips, double CellsPerFrame)[]
        {
            ("Player", ["walk_left", "walk_right", "crawl_left", "crawl_right", "climb_up", "climb_down", "hang_left", "hang_right", "clamber_left", "clamber_right"], 2.4),
            ("Player", ["swim_left", "swim_right", "swim_up", "swim_down"], 5.4),
            ("Rope", ["horizontal_left", "horizontal_right", "vertical_up", "vertical_down"], 1.0),
            ("Chain", ["horizontal_left", "horizontal_right", "vertical_up", "vertical_down"], 1.0),
            ("Conveyor", ["horizontal_left", "horizontal_right", "vertical_up", "vertical_down"], 1.0),
            ("WaterSurface", ["horizontal_left", "horizontal_right"], 3.0),
            ("WaterSurface", ["vertical_down"], 1.0),
        };

        foreach (var (asset, clips, cellsPerFrame) in expectations)
        {
            var sprite = asset == "Player"
                ? await loader.LoadPlayerAsync(asset, clips, worldName: null)
                : await loader.LoadAsync(asset, clips, worldName: null);
            foreach (var clip in clips)
            {
                Assert.AreEqual(cellsPerFrame, sprite.GetClip(clip).CellsPerFrame, $"{asset}.{clip}");
                if (asset != "Player")
                {
                    Assert.HasCount(3, sprite.GetClip(clip).Frames, $"{asset}.{clip} should be a 3-cell unit shifting one cell per frame.");
                }
            }
        }
    }
}

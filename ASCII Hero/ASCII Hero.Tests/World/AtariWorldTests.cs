using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.Browser;
using ASCII_Hero.Client.Game.Physics;
using ASCII_Hero.Client.Game.Rendering;
using ASCII_Hero.Client.Game.World;

namespace ASCII_Hero.Tests.World;

[TestClass]
public sealed class AtariWorldTests
{

    [TestMethod]
    public async Task Atari_IsHiddenWithStationaryLocalLogoAndNoPlayer()
    {
        var provider = new DiskAssetFileProvider();
        var names = await WorldCatalog.LoadWorldNamesAsync(provider);
        Assert.DoesNotContain("_EasterEggs/Atari", names);
        var world = await World2D.LoadAsync(provider, "_EasterEggs/Atari");
        Assert.AreEqual(80, world.WidthCells);
        Assert.AreEqual(25, world.HeightCells);
        Assert.AreEqual(0.0, world.Gravity);
        Assert.IsNull(world.Player.Sprite);
        var body = Assert.ContainsSingle(world.Objects);
        Assert.IsInstanceOfType<KinematicObject2D>(body);
        Assert.AreSame<object>(body, world.CameraTarget);
        Assert.AreEqual("AtariLogo", body.Sprite.Name);
        Assert.AreEqual(MotionMode.Kinematic, body.MotionMode);
        Assert.IsTrue(body.IsPassable);
        Assert.AreEqual(new Vector2D(18, 1), body.Position);
        Assert.AreEqual(new Vector2D(44, 22), body.Size);
        Assert.AreEqual(Vector2D.Zero, body.Velocity);
        Assert.IsNotNull(await provider.TryReadTextAsync("Assets/Worlds/_EasterEggs/Atari/Sprites/AtariLogo/AtariLogo_settings.ini"));
        Assert.IsNull(await provider.TryReadTextAsync("Assets/Global/Sprites/AtariLogo/AtariLogo_settings.ini"));
    }

    [TestMethod]
    public async Task AtariLogo_AdvancesAndLoopsAtConfiguredTiming()
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "_EasterEggs/Atari");
        var logo = Assert.ContainsSingle(world.Objects);
        var clip = logo.Clip;
        Assert.HasCount(16, clip.Frames);
        Assert.AreEqual(AnimationMode.Loop, clip.AnimationMode);
        Assert.AreEqual(0.12, clip.FrameDurationSeconds);
        var animation = new AnimationSystem();
        foreach (var frame in clip.Frames)
        {
            Assert.AreSame(frame, logo.Frame);
            animation.Update(world, 0.12);
        }
        Assert.AreSame(clip.Frames[0], logo.Frame);
    }

    [TestMethod]
    public async Task Atari_UsesExistingPhysicsAnimationAndRendererWithoutMotionOrScrolling()
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "_EasterEggs/Atari");
        var logo = Assert.ContainsSingle(world.Objects);
        var physics = new PhysicsSystem();
        var collision = new CollisionSystem();
        var animation = new AnimationSystem();
        var camera = new Camera();
        var renderer = new WorldRenderer();
        var input = new InputState();
        input.KeyDown("ArrowRight");
        input.KeyDown("Space");
        camera.SnapTo(logo.Position, logo.Size, worldWidthCells: 80, worldHeightCells: 25, viewportWidthCells: 80, viewportHeightCells: 25);
        for (var step = 0; step < 1200; step++)
        {
            physics.Step(world, input, 0.01);
            collision.Resolve(world, 0.01);
            animation.Update(world, 0.01);
            camera.Follow(logo.Position, logo.Size, worldWidthCells: 80, worldHeightCells: 25, viewportWidthCells: 80, viewportHeightCells: 25, deltaSeconds: 0.01);
        }
        Assert.AreEqual(new Vector2D(18, 1), logo.Position);
        Assert.AreEqual(Vector2D.Zero, logo.Velocity);
        Assert.AreEqual(Vector2D.Zero, camera.Position);
        Assert.AreSame(logo, Assert.ContainsSingle(world.Objects));
        Assert.AreEqual(PendingTransition.None, world.PendingTransition);
        Assert.IsEmpty(world.DrainPendingSounds());
        var glyphs = renderer.BuildFrame(world, camera, 80, 25);
        var bandGlyph = glyphs.Single(glyph => glyph.PixelX == 36 * renderer.CellWidthPixels && glyph.PixelY == renderer.CellHeightPixels);
        Assert.AreEqual(logo.Frame.Chars[0, 18], bandGlyph.Character);
        Assert.AreEqual(world.Palette.TryGetColor(logo.Frame.Fore[0, 18]), bandGlyph.ForeColor);
        Assert.AreEqual(world.Palette.TryGetColor(logo.Frame.Back[0, 18]), bandGlyph.BackColor);
    }

}

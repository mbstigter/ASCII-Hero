using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.Browser;
using ASCII_Hero.Client.Game.Physics;
using ASCII_Hero.Client.Game.Rendering;
using ASCII_Hero.Client.Game.World;

namespace ASCII_Hero.Tests.World;

[TestClass]
public sealed class AtariWorldTests
{
    private const string RainbowCodes = "23456789ABCDEFGHIJKLMNOPQRSTUVWX";

    [TestMethod]
    public async Task Atari_IsSelectableAfterAmigaWithStationaryLocalLogoAndNoPlayer()
    {
        var provider = new DiskAssetFileProvider();
        var names = (await WorldCatalog.LoadWorldNamesAsync(provider)).ToList();
        Assert.IsGreaterThanOrEqualTo(0, names.IndexOf("Atari"));
        Assert.AreEqual(names.IndexOf("Amiga") + 1, names.IndexOf("Atari"));
        var world = await World2D.LoadAsync(provider, "Atari");
        Assert.AreEqual(80, world.WidthCells);
        Assert.AreEqual(25, world.HeightCells);
        Assert.AreEqual('0', world.WorldBackdrop);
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
        Assert.IsNotNull(await provider.TryReadTextAsync("Assets/Worlds/Atari/Sprites/AtariLogo/AtariLogo_settings.ini"));
        Assert.IsNull(await provider.TryReadTextAsync("Assets/Global/Sprites/AtariLogo/AtariLogo_settings.ini"));
    }

    [TestMethod]
    public async Task Atari_LocalPaletteHasShadedRainbowAndDoesNotChangeGlobalOrAmigaColors()
    {
        var provider = new DiskAssetFileProvider();
        var palette = await ColorPalette.LoadAsync(provider, "Atari");
        var global = await ColorPalette.LoadAsync(provider, null);
        var amiga = await ColorPalette.LoadAsync(provider, "Amiga");
        Assert.AreEqual("#101010", palette.TryGetColor('0'));
        Assert.AreEqual("#9A9A9A", palette.TryGetColor('1'));
        Assert.AreEqual("#4AABB5", palette.TryGetColor('2'));
        Assert.AreEqual("#70B5EA", palette.TryGetColor('4'));
        Assert.AreEqual("#B48BE8", palette.TryGetColor('8'));
        Assert.AreEqual("#DD93C3", palette.TryGetColor('C'));
        Assert.AreEqual("#DFCA57", palette.TryGetColor('M'));
        Assert.AreEqual("#78C876", palette.TryGetColor('S'));
        Assert.AreEqual("#000000", global.TryGetColor('0'));
        Assert.AreEqual("#3A3D45", global.TryGetColor('1'));
        Assert.AreEqual("#17437A", global.TryGetColor('H'));
        Assert.AreEqual("#244C9C", amiga.TryGetColor('H'));
        var colors = new HashSet<string>();
        static int Brightness(string hex) => Convert.ToInt32(hex.Substring(1, 2), 16) +
            Convert.ToInt32(hex.Substring(3, 2), 16) + Convert.ToInt32(hex.Substring(5, 2), 16);
        for (var index = 0; index < RainbowCodes.Length; index += 2)
        {
            var highlight = palette.TryGetColor(RainbowCodes[index]);
            var shadow = palette.TryGetColor(RainbowCodes[index + 1]);
            Assert.IsNotNull(highlight);
            Assert.IsNotNull(shadow);
            Assert.IsGreaterThan(Brightness(shadow), Brightness(highlight));
            colors.Add(highlight);
            colors.Add(shadow);
        }
        Assert.HasCount(32, colors);
    }

    [TestMethod]
    public async Task AtariLogo_RainbowCyclesDownwardWhileSilhouetteAndGreyWordmarkStayFixed()
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "Atari");
        var logo = Assert.ContainsSingle(world.Objects);
        var clip = logo.Clip;
        Assert.HasCount(16, clip.Frames);
        Assert.AreEqual(AnimationMode.Loop, clip.AnimationMode);
        Assert.AreEqual(0.12, clip.FrameDurationSeconds);
        var animation = new AnimationSystem();
        for (var index = 0; index < clip.Frames.Count; index++)
        {
            var frame = clip.Frames[index];
            Assert.AreSame(frame, logo.Frame);
            Assert.AreEqual(44, frame.Width);
            Assert.AreEqual(22, frame.Height);
            for (var y = 0; y < frame.Height; y++)
            {
                for (var x = 0; x < frame.Width; x++)
                {
                    Assert.AreEqual(clip.Frames[0].Chars[y, x], frame.Chars[y, x]);
                    if (frame.Chars[y, x] == '.')
                    {
                        Assert.AreEqual('.', frame.Fore[y, x]);
                        Assert.AreEqual('.', frame.Back[y, x]);
                        continue;
                    }
                    if (y < 16)
                    {
                        Assert.AreEqual('▀', frame.Chars[y, x]);
                        var band = (y - index + 16) % 16;
                        Assert.AreEqual(RainbowCodes[band * 2], frame.Fore[y, x]);
                        Assert.AreEqual(RainbowCodes[band * 2 + 1], frame.Back[y, x]);
                        Assert.AreEqual(frame.Chars[y, x], frame.Chars[y, 39 - x]);
                    }
                    else
                    {
                        Assert.AreEqual('1', frame.Fore[y, x]);
                        Assert.AreEqual(clip.Frames[0].Back[y, x], frame.Back[y, x]);
                        Assert.IsTrue(frame.Back[y, x] is '1' or '.');
                    }
                }
            }
            Assert.AreEqual('.', frame.Chars[16, 18]);
            Assert.AreEqual('®', frame.Chars[17, 42]);
            Assert.AreEqual('▀', frame.Chars[21, 0]);
            Assert.AreEqual('▀', frame.Chars[21, 38]);
            animation.Update(world, 0.12);
        }
        Assert.AreSame(clip.Frames[0], logo.Frame);
    }

    [TestMethod]
    public async Task Atari_UsesExistingPhysicsAnimationAndRendererWithoutMotionOrScrolling()
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "Atari");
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
        Assert.AreEqual('▀', bandGlyph.Character);
        Assert.AreEqual(world.Palette.TryGetColor(logo.Frame.Fore[0, 18]), bandGlyph.ForeColor);
        Assert.AreEqual(world.Palette.TryGetColor(logo.Frame.Back[0, 18]), bandGlyph.BackColor);
        var wordmark = glyphs.Single(glyph => glyph.PixelX == 18 * renderer.CellWidthPixels && glyph.PixelY == 22 * renderer.CellHeightPixels);
        Assert.AreEqual("#9A9A9A", wordmark.ForeColor);
        Assert.AreEqual("#9A9A9A", wordmark.BackColor);
    }

    [TestMethod]
    public async Task Atari_ThumbnailIsStillSymmetricFujiWithLocalRainbowAndBackdrop()
    {
        var summary = await WorldCatalog.LoadAsync(new DiskAssetFileProvider(), "Atari");
        Assert.AreEqual("Atari", summary.Title);
        Assert.AreEqual('0', summary.WorldBackdrop);
        Assert.AreEqual("#101010", summary.Palette.TryGetColor('0'));
        var frame = Assert.ContainsSingle(summary.ThumbnailFrames);
        Assert.AreEqual(16, frame.Chars.GetLength(1));
        Assert.AreEqual(8, frame.Chars.GetLength(0));
        for (var y = 0; y < 8; y++)
        {
            for (var x = 0; x < 16; x++)
            {
                Assert.AreEqual(frame.Chars[y, x], frame.Chars[y, 15 - x]);
                if (frame.Chars[y, x] == '.')
                {
                    Assert.AreEqual('.', frame.Fore[y, x]);
                    Assert.AreEqual('.', frame.Back[y, x]);
                }
                else
                {
                    Assert.AreEqual('▀', frame.Chars[y, x]);
                    Assert.AreEqual(RainbowCodes[y * 4], frame.Fore[y, x]);
                    Assert.AreEqual(RainbowCodes[y * 4 + 1], frame.Back[y, x]);
                }
            }
            Assert.AreEqual('▀', frame.Chars[y, 7]);
            Assert.AreEqual('.', frame.Chars[y, 6]);
        }
        summary.AdvanceThumbnailAnimation(10);
        Assert.AreSame(frame, summary.CurrentThumbnailFrame);
    }
}

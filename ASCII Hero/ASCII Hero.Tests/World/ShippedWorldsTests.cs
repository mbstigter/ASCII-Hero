using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.Rendering;
using ASCII_Hero.Client.Game.World;

namespace ASCII_Hero.Tests.World;

/// <summary>
/// Loads every shipped world exactly as the game does, so any change that makes a real world
/// fail to load (e.g. stricter asset validation) is caught here.
/// </summary>
[TestClass]
public sealed class ShippedWorldsTests
{
    public static IEnumerable<object[]> WorldNames()
    {
        var lines = File.ReadAllLines(Path.Combine(DiskAssetFileProvider.WwwRoot, "Assets", "Global", "Worlds.ini"));
        var order = lines
            .Select(line => line.Split(';')[0].Trim())
            .First(line => line.StartsWith("Order", StringComparison.OrdinalIgnoreCase));
        return order[(order.IndexOf('=') + 1)..]
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(name => new object[] { name });
    }

    private static readonly string[] expected = ["Key", "Rock", "HealthPack", "Torch", "Flashlight", "JetPack"];
    private static readonly string[] expectedArray = ["icon", "icon", "icon", "icon", "icon", "icon"];
    private static readonly char[] expectedArray0 = ['^', ' ', '^'];
    private static readonly char[] expectedArray1 = [' ', '^', ' '];

    [TestMethod]
    public async Task DiskAssets_ExactPathReturnsContent()
    {
        var provider = new DiskAssetFileProvider();
        var expectedContent = File.ReadAllText(Path.Combine(DiskAssetFileProvider.WwwRoot, "Assets", "Global", "Settings.ini"));

        Assert.AreEqual(expectedContent, await provider.TryReadTextAsync("Assets/Global/Settings.ini"));
    }

    [TestMethod]
    [DataRow("Assets/Global/settings.ini")]
    [DataRow("Assets/global/Settings.ini")]
    [DataRow("Assets/Global/missing.ini")]
    public async Task DiskAssets_InexactOrMissingPathReturnsNull(string path)
    {
        var provider = new DiskAssetFileProvider();

        Assert.IsNull(await provider.TryReadTextAsync(path));
    }

    [TestMethod]
    [DynamicData(nameof(WorldNames))]
    public async Task ShippedWorld_Loads(string worldName)
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), worldName);

        Assert.IsNotNull(world);
        foreach (var item in world.Objects.OfType<Collectable2D>())
        {
            var pickupSound = item.Type switch
            {
                CollectableType.Diamond => "DiamondPickup",
                CollectableType.Ring => "RingPickup",
                CollectableType.Resource => "Pickup",
                _ => null
            };
            if (pickupSound is not null)
            {
                Assert.AreEqual(pickupSound, item.CollectSoundName);
                Assert.IsTrue(world.Sounds.Definitions.Any(sound => sound.Name == pickupSound));
            }
        }

    }

    [TestMethod]
    public async Task Parallax_PickupGroupsHaveExpectedSpacingCountsAndScore()
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "Parallax");
        var rings = world.Objects.OfType<Collectable2D>().Where(item => item.Type == CollectableType.Ring).ToArray();
        var diamonds = world.Objects.OfType<Collectable2D>().Where(item => item.Type == CollectableType.Diamond).ToArray();
        Assert.HasCount(10, rings);
        Assert.HasCount(80, diamonds);
        Assert.IsEmpty(world.Decorations);
        Assert.AreEqual(130,
            rings.Length * ASCII_Hero.Client.Game.Constants.GameDefaults.RingScore
            + diamonds.Length * ASCII_Hero.Client.Game.Constants.GameDefaults.DiamondScore);
        var flag = Assert.ContainsSingle(world.Objects.OfType<Collectable2D>().Where(item => item.Type == CollectableType.WorldEnd));
        Assert.AreEqual(new Vector2D(193, 19), flag.Position);
        Assert.AreEqual(24, flag.Bottom);
        Assert.IsLessThanOrEqualTo((double)world.WidthCells, flag.Right);
        Assert.AreEqual("WorldEnd", flag.CollectSoundName);

        for (var platform = 0; platform < 10; platform++)
        {
            var offset = 19 * platform;
            foreach (var col in new[] { 12, 14, 16 })
            {
                var diamond = Assert.ContainsSingle(diamonds.Where(item => item.Position.X == col + offset && item.Position.Y == 17));
                Assert.AreEqual(new Vector2D(1, 1), diamond.Size);
            }
            foreach (var col in new[] { 10, 12, 14, 16, 18 })
            {
                var diamond = Assert.ContainsSingle(diamonds.Where(item => item.Position.X == col + offset && item.Position.Y == 22));
                Assert.AreEqual(new Vector2D(1, 1), diamond.Size);
            }
            var ring = Assert.ContainsSingle(rings.Where(item => item.Position.X == 23 + offset && item.Position.Y == 11));
            Assert.AreEqual(new Vector2D(3, 3), ring.Size);
        }
    }

    [TestMethod]
    public async Task FanVariants_LoadBothStatesWithDirectionAndAnimation()
    {
        string[] orientations = ["horizontal_up", "horizontal_down", "vertical_left", "vertical_right"];
        var names = orientations.SelectMany(orientation =>
        {
            var parts = orientation.Split('_');
            return new[] { $"{parts[0]}_off_{parts[1]}", $"{parts[0]}_on_{parts[1]}" };
        }).ToArray();
        var sprite = await new SpriteLoader(new DiskAssetFileProvider()).LoadAsync("Fan", names, worldName: null);
        foreach (var orientation in orientations)
        {
            var parts = orientation.Split('_');
            var off = sprite.GetClip($"{parts[0]}_off_{parts[1]}");
            var on = sprite.GetClip($"{parts[0]}_on_{parts[1]}");
            var facing = Enum.Parse<Facing>(parts[1], ignoreCase: true);
            Assert.AreEqual(facing, off.Facing);
            Assert.AreEqual(facing, on.Facing);
            Assert.AreEqual(parts[0] == "horizontal" ? TileAxis.Horizontal : TileAxis.Vertical, on.TileAxis);
            Assert.AreEqual(on.TileAxis, off.TileAxis);
            Assert.IsGreaterThan(1, on.Frames.Count);
            Assert.IsNotNull(on.FrameDurationSeconds);
        }
    }

    [TestMethod]
    [DataRow("Ladder", "vertical", TileAxis.Vertical)]
    [DataRow("Ladder", "horizontal", TileAxis.Horizontal)]
    [DataRow("Pipe", "vertical", TileAxis.Vertical)]
    [DataRow("Pipe", "horizontal", TileAxis.Horizontal)]
    public async Task IndustrialClimbables_MatchDefaultGeometryAndTile(string asset, string orientation, TileAxis axis)
    {
        var industrialName = $"industrial_{orientation}";
        var sprite = await new SpriteLoader(new DiskAssetFileProvider()).LoadAsync(asset, [orientation, industrialName], null);
        var normal = sprite.GetClip(orientation);
        var industrial = sprite.GetClip(industrialName);
        var source = Assert.ContainsSingle(normal.Frames);
        var frame = Assert.ContainsSingle(industrial.Frames);
        Assert.AreEqual(axis, normal.TileAxis);
        Assert.AreEqual(axis, industrial.TileAxis);
        Assert.AreEqual(source.Width, frame.Width);
        Assert.AreEqual(source.Height, frame.Height);
        var tiled = SpriteFrameTiler.Tile(frame, industrial.TileAxis, 7);
        Assert.AreEqual(axis == TileAxis.Horizontal ? 7 : frame.Width, tiled.Width);
        Assert.AreEqual(axis == TileAxis.Vertical ? 7 : frame.Height, tiled.Height);
        for (var y = 0; y < tiled.Height; y++)
        {
            for (var x = 0; x < tiled.Width; x++)
            {
                Assert.AreEqual(frame.Chars[y % frame.Height, x % frame.Width], tiled.Chars[y, x]);
                Assert.AreEqual(frame.Fore[y % frame.Height, x % frame.Width], tiled.Fore[y, x]);
            }
        }
    }

    [TestMethod]
    [DataRow("Button")]
    [DataRow("Lever")]
    public async Task IndustrialSwitches_SelectTheirOwnStateArtwork(string asset)
    {
        var names = new[] { "industrial_off", "industrial_on" };
        var sprite = await new SpriteLoader(new DiskAssetFileProvider()).LoadAsync(asset, names, worldName: null);
        var switchObject = new Switch2D();
        switchObject.SpawnTwoState(sprite, "industrial_off", "industrial_on", initialOn: false, new Vector2D(0, 0));
        foreach (var state in new[] { "off", "on", "off" })
        {
            switchObject.SetState(state == "on");
            var clip = sprite.GetClip($"industrial_{state}");
            Assert.AreSame(clip, switchObject.Clip);
            Assert.AreSame(clip.Frames[clip.DefaultFrame], switchObject.Frame);
        }
    }

    [TestMethod]
    public async Task AncientVerticalAnchors_BothDirectionsHaveMatchingArtworkAndWorldUsesDown()
    {
        var sprite = await new SpriteLoader(new DiskAssetFileProvider()).LoadAsync(
            "AnchorVertical", ["ancient_down", "ancient_up"], worldName: null);
        var down = sprite.GetClip("ancient_down").Frames[0];
        var up = sprite.GetClip("ancient_up").Frames[0];
        Assert.AreEqual(3, down.Width);
        Assert.AreEqual(3, down.Height);
        Assert.AreEqual(down.Width, up.Width);
        Assert.AreEqual(down.Height, up.Height);
        for (var y = 0; y < down.Height; y++)
        {
            for (var x = 0; x < down.Width; x++)
            {
                Assert.AreEqual(down.Chars[y, x], up.Chars[y, x]);
                Assert.AreEqual(down.Fore[y, x], up.Fore[y, x]);
                Assert.AreEqual(down.Back[y, x], up.Back[y, x]);
            }
        }
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "AncientWorld");
        var anchors = world.Objects.Where(body => body.Sprite.Name == "AnchorVertical").ToList();
        Assert.IsNotEmpty(anchors);
        Assert.IsTrue(anchors.All(body => body.Clip.Name == "ancient_down"));
    }

    [TestMethod]
    [DataRow("AncientWorld", "Light/Torch", "Wood")]
    [DataRow("Throwables", "Light/WallLamp", "Steel")]
    public async Task ShippedLights_UseTheirDefaultMaterialPhysics(string worldName, string asset, string materialName)
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), worldName);
        var lights = world.Objects.Where(body => body.Sprite.Name == asset).ToArray();
        Assert.IsNotEmpty(lights);
        var material = world.Materials.Get(materialName);
        foreach (var light in lights)
        {
            Assert.AreEqual(materialName, light.Sprite.DefaultMaterial);
            Assert.AreEqual(materialName, light.MaterialName);
            Assert.AreEqual(material.Density, light.Density);
            Assert.AreEqual(material.Friction, light.Friction);
            Assert.AreEqual(material.Restitution, light.Restitution);
            Assert.AreEqual(material.Hardness, light.Hardness);
        }
    }

    [TestMethod]
    public async Task Throwables_BrickWallMatchesEveryThumbnailFrame()
    {
        var provider = new DiskAssetFileProvider();
        var world = await World2D.LoadAsync(provider, "Throwables");
        var wall = Assert.ContainsSingle(world.Objects.Where(body => body.Sprite.Name == "Wall"));
        var brick = world.Materials.Get("Brick");
        Assert.AreEqual("Brick", wall.MaterialName);
        Assert.AreEqual(brick.Density, wall.Density);
        Assert.AreEqual(brick.Friction, wall.Friction);
        Assert.AreEqual(brick.Restitution, wall.Restitution);
        Assert.AreEqual(brick.Hardness, wall.Hardness);
        Assert.AreEqual('^', wall.Frame.Chars[0, 0]);
        Assert.AreEqual('L', wall.Frame.Fore[0, 0]);
        Assert.AreEqual('K', wall.Frame.Back[0, 0]);
        var renderer = new WorldRenderer();
        var rendered = renderer.BuildFrame(world, new Camera(), 100, 25)
            .Single(glyph => glyph.PixelX == wall.Position.X * renderer.CellWidthPixels && glyph.PixelY == wall.Position.Y * renderer.CellHeightPixels);
        Assert.AreEqual('■', rendered.Character);
        Assert.AreEqual(world.Palette.TryGetColor('L'), rendered.ForeColor);
        Assert.AreEqual(world.Palette.TryGetColor('K'), rendered.BackColor);
        var summary = await WorldCatalog.LoadAsync(provider, "Throwables");
        Assert.HasCount(4, summary.ThumbnailFrames);
        foreach (var frame in summary.ThumbnailFrames)
        {
            for (var y = 4; y <= 6; y++)
            {
                Assert.AreEqual('■', frame.Chars[y, 0]);
                Assert.AreEqual('L', frame.Fore[y, 0]);
                Assert.AreEqual('K', frame.Back[y, 0]);
            }
        }
    }

    [TestMethod]
    public async Task Throwables_WallLightBulbsAlignWithSecondRockAndHealthPack()
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "Throwables");
        var lights = world.Objects.OfType<Device2D>()
            .Where(body => body.Sprite.Name == "Light/WallLamp" && body.Clip.Name == "on")
            .OrderBy(body => body.Position.X).ToList();
        Assert.HasCount(2, lights);
        var secondRock = world.Objects.OfType<ThrowableObject2D>().OrderBy(body => body.Position.X).ElementAt(1);
        var healthPack = world.Objects.OfType<Collectable2D>().Single(body => body.ContainerGearName == "HealthPack");
        Assert.AreEqual(secondRock.Position.X, lights[0].Position.X);
        Assert.AreEqual(healthPack.Position.X + (healthPack.Size.X - 1) / 2, lights[1].Position.X);
        var renderer = new WorldRenderer();
        var camera = new Camera();
        foreach (var light in lights)
        {
            Assert.IsTrue(light.IsPassable);
            Assert.AreEqual(MotionMode.Static, light.MotionMode);
            Assert.AreEqual(19.0, light.Position.Y + 1);
            Assert.IsTrue(light.IsOn);
            Assert.AreEqual('⊙', light.Frame.Chars[1, 0]);
            Assert.IsNotNull(light.Frame.Light);
            Assert.IsNull(light.LightColor);
            Assert.IsNull(light.ForeColorOverride);
            var glyphs = renderer.BuildFrame(world, camera, 100, 25);
            var bulb = glyphs.Single(glyph => glyph.Character == '⊙' && glyph.PixelX == light.Position.X * renderer.CellWidthPixels && glyph.PixelY == (light.Position.Y + 1) * renderer.CellHeightPixels);
            Assert.AreEqual(world.Palette.TryGetColor('Z'), bulb.ForeColor);
            var cap = glyphs.Single(glyph => glyph.Character == '⁔' && glyph.PixelX == light.Position.X * renderer.CellWidthPixels && glyph.PixelY == light.Position.Y * renderer.CellHeightPixels);
            Assert.AreEqual(world.Palette.TryGetColor('U'), cap.ForeColor);
            light.Tick(1);
            Assert.IsTrue(light.IsOn);
            Assert.IsNotNull(light.Frame.Light);
            bulb = renderer.BuildFrame(world, camera, 100, 25)
                .Single(glyph => glyph.Character == '⊙' && glyph.PixelX == light.Position.X * renderer.CellWidthPixels && glyph.PixelY == (light.Position.Y + 1) * renderer.CellHeightPixels);
            Assert.AreEqual(world.Palette.TryGetColor('Z'), bulb.ForeColor);
            light.ForeColorOverride = '3';
            bulb = renderer.BuildFrame(world, camera, 100, 25)
                .Single(glyph => glyph.Character == '⊙' && glyph.PixelX == light.Position.X * renderer.CellWidthPixels && glyph.PixelY == (light.Position.Y + 1) * renderer.CellHeightPixels);
            Assert.AreEqual(world.Palette.TryGetColor('3'), bulb.ForeColor);
            cap = renderer.BuildFrame(world, camera, 100, 25)
                .Single(glyph => glyph.Character == '⁔' && glyph.PixelX == light.Position.X * renderer.CellWidthPixels && glyph.PixelY == light.Position.Y * renderer.CellHeightPixels);
            Assert.AreEqual(world.Palette.TryGetColor('U'), cap.ForeColor);
            light.Tick(0.18);
            bulb = renderer.BuildFrame(world, camera, 100, 25)
                .Single(glyph => glyph.Character == '⊙' && glyph.PixelX == light.Position.X * renderer.CellWidthPixels && glyph.PixelY == (light.Position.Y + 1) * renderer.CellHeightPixels);
            Assert.AreEqual(world.Palette.TryGetColor('3'), bulb.ForeColor);
        }
    }

    [TestMethod]
    public async Task Throwables_BouncyPadAndRocksHaveExpectedPlacement()
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "Throwables");
        var pad = world.Objects.OfType<StaticObject2D>().Single(body => body.MaterialName == "Rubber");

        Assert.AreEqual(57.0, pad.Position.X);
        Assert.AreEqual(23.0, pad.Position.Y);
        Assert.AreEqual(9.0, pad.Size.X);
        Assert.AreEqual(1.0, pad.Size.Y);
        Assert.AreEqual(1.2, pad.Restitution);
        Assert.AreEqual(0.1, pad.Hardness);
        Assert.AreEqual('F', pad.ForeColorOverride);
        Assert.IsFalse(pad.IsPassable);

        var rocks = world.Objects.OfType<ThrowableObject2D>().OrderByDescending(body => body.Position.X).Take(2).ToArray();
        Assert.HasCount(2, rocks);
        Assert.AreEqual(64.0, rocks[0].Position.X);
        Assert.AreEqual(9.0, rocks[0].Position.Y);
        Assert.AreEqual(61.0, rocks[1].Position.X);
        Assert.AreEqual(10.0, rocks[1].Position.Y);
    }

    [TestMethod]
    public async Task Throwables_BlinkingLightUsesRedBulbInBothStates()
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "Throwables");
        var lamp = world.Objects.OfType<Device2D>().Single(body => body.Sprite.Name == "Light");
        Assert.AreEqual(49.0, lamp.Position.X);
        Assert.AreEqual(18.0, lamp.Position.Y);
        Assert.IsTrue(lamp.IsPassable);
        Assert.IsTrue(lamp.IsOn);
        Assert.AreEqual('●', lamp.Frame.Chars[0, 0]);
        Assert.IsNotNull(lamp.Frame.Light);
        Assert.AreEqual(new LightColor(153, 34, 0), lamp.LightColor);

        world.Objects.RemoveAll(body => body != lamp);
        var renderer = new WorldRenderer();
        var camera = new Camera();
        var on = Assert.ContainsSingle(renderer.BuildFrame(world, camera, 100, 25).Where(glyph => glyph.Character == '●'));
        Assert.AreEqual(world.Palette.TryGetColor('L'), on.ForeColor);
        Assert.IsNotEmpty(LightingRenderer.BuildFrame(world, camera, 100, 25, 16, 32).Lights);

        lamp.Tick(1);
        Assert.IsFalse(lamp.IsOn);
        Assert.AreEqual('●', lamp.Frame.Chars[0, 0]);
        Assert.IsNull(lamp.Frame.Light);
        var off = Assert.ContainsSingle(renderer.BuildFrame(world, camera, 100, 25).Where(glyph => glyph.Character == '●'));
        Assert.AreEqual(world.Palette.TryGetColor('L'), off.ForeColor);
        Assert.IsEmpty(LightingRenderer.BuildFrame(world, camera, 100, 25, 16, 32).Lights);
        lamp.ForeColorOverride = null;
        Assert.AreEqual(world.Palette.TryGetColor('Z'), Assert.ContainsSingle(renderer.BuildFrame(world, camera, 100, 25).Where(glyph => glyph.Character == '●')).ForeColor);

        lamp.Tick(1);
        Assert.IsTrue(lamp.IsOn);
        Assert.AreEqual('●', lamp.Frame.Chars[0, 0]);
    }

    [TestMethod]
    public async Task ShippedPlayer_UsesExpectedGearIconsAndCoreSounds()
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "AncientWorld");

        CollectionAssert.AreEqual(expected, world.Player.Gear.Select(gear => gear.Name).ToArray());
        CollectionAssert.AreEqual(expectedArray, world.Player.Gear.Select(gear => gear.IconClipName).ToArray());
        Assert.IsTrue(world.Player.Gear.All(gear => gear.IconFrame is not null));
        var healthPackIcon = world.Player.Gear.Single(gear => gear.Name == "HealthPack").IconFrame!;
        Assert.AreEqual(2, healthPackIcon.Height);
        Assert.AreEqual('⁔', healthPackIcon.Chars[0, 1]);
        Assert.AreEqual('^', healthPackIcon.Fore[0, 1]);
        CollectionAssert.AreEqual(expectedArray0, Enumerable.Range(0, healthPackIcon.Width).Select(col => healthPackIcon.Fore[1, col]).ToArray());
        CollectionAssert.AreEqual(expectedArray1, Enumerable.Range(0, healthPackIcon.Width).Select(col => healthPackIcon.Back[1, col]).ToArray());
        Assert.AreEqual("PlayerHurt", world.Player.HurtSoundName);
        Assert.AreEqual("PlayerKill", world.Player.KillSoundName);
        var hurt = world.Sounds.Definitions.Single(sound => sound.Name == "PlayerHurt");
        var kill = world.Sounds.Definitions.Single(sound => sound.Name == "PlayerKill");
        Assert.AreNotEqual(hurt.DurationSeconds, kill.DurationSeconds);
    }
}

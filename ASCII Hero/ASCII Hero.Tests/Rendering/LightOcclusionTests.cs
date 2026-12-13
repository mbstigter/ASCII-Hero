using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.Rendering;
using ASCII_Hero.Client.Game.World;

namespace ASCII_Hero.Tests.Rendering;

[TestClass]
public sealed class LightOcclusionTests
{
    private sealed class SettingsProvider(string suffix, string text) : IAssetFileProvider
    {
        private readonly DiskAssetFileProvider _disk = new();

        public Task<string?> TryReadTextAsync(string path) => path.EndsWith(suffix, StringComparison.Ordinal)
            ? Task.FromResult<string?>(text) : _disk.TryReadTextAsync(path);
    }

    private sealed class SubWorldOverrideProvider(string oldValue, string newValue) : IAssetFileProvider
    {
        private readonly DiskAssetFileProvider _disk = new();

        public async Task<string?> TryReadTextAsync(string path)
        {
            var text = await _disk.TryReadTextAsync(path);
            if (text is null || !path.EndsWith("AncientWorld_1_objects.ini", StringComparison.Ordinal))
            {
                return text;
            }
            var normalized = text.Replace("\r\n", "\n", StringComparison.Ordinal);
            Assert.Contains(oldValue, normalized);
            return normalized.Replace(oldValue, newValue, StringComparison.Ordinal);
        }
    }

    private static StaticObject2D Spawn(char glyph, int width, int height, Vector2D position, byte[,]? light = null,
        int offsetX = 0, int offsetY = 0, double? originX = null, double? originY = null)
    {
        var body = new StaticObject2D();
        body.Spawn(Sprite(glyph, width, height, light, offsetX, offsetY, originX, originY), "on", 0, position);
        return body;
    }

    private static SpriteAsset Sprite(char glyph, int width, int height, byte[,]? light = null,
        int offsetX = 0, int offsetY = 0, double? originX = null, double? originY = null)
    {
        char[,] grid(char fill)
        {
            var array = new char[height, width];
            for (var row = 0; row < height; row++)
            {
                for (var col = 0; col < width; col++)
                {
                    array[row, col] = fill;
                }
            }
            return array;
        }
        return new SpriteAsset
        {
            Name = "Test",
            EmptyChar = ' ',
            LightOffsetX = offsetX,
            LightOffsetY = offsetY,
            LightOriginX = originX,
            LightOriginY = originY,
            Clips = new Dictionary<string, SpriteClip>
            {
                ["on"] = new()
                {
                    Name = "on",
                    Frames = [new SpriteFrame { Chars = grid(glyph), Fore = grid(' '), Back = grid(' '), Light = light }],
                },
            },
        };
    }

    private static StaticObject2D Wall(int x, int y, int width = 1, int height = 1) =>
        Spawn('#', width, height, new Vector2D(x, y));

    /// <summary>A one-cell lamp at (10, 5) whose seven-cell mask spans x 7..13 around the lamp.</summary>
    private static StaticObject2D RowLamp(double? originX = null, int x = 10) =>
        Spawn('*', 1, 1, new Vector2D(x, 5), light: new byte[,] { { 8, 8, 8, 8, 8, 8, 8 } },
            offsetX: -3, originX: originX);

    private static async Task<World2D> EmptyWorld(params Body2D[] bodies)
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "IndustrialWorld");
        world.Objects.Clear();
        world.Objects.AddRange(bodies);
        return world;
    }

    private static Dictionary<(double X, double Y), double> LitCells(World2D world) =>
        LightingRenderer.BuildFrame(world, new Camera(), 124, 25, 1, 1).Lights
            .ToDictionary(rectangle => (rectangle.X, rectangle.Y), rectangle => rectangle.Lighting);

    [TestMethod]
    public async Task Wall_FaceStaysLitAndEverythingBehindItIsDark()
    {
        var world = await EmptyWorld(RowLamp(), Wall(12, 5));
        CollectionAssert.AreEquivalent(new double[] { 7, 8, 9, 10, 11, 12 }, LitCells(world).Keys.Select(cell => cell.X).ToArray());
    }

    [TestMethod]
    public async Task PassableObjects_DoNotBlockLight()
    {
        var wall = Wall(12, 5);
        wall.IsPassable = true;
        var world = await EmptyWorld(RowLamp(), wall);
        Assert.HasCount(7, LitCells(world));
    }

    [TestMethod]
    public async Task HiddenObjects_DoNotBlockLight()
    {
        var gate = new Gate2D();
        var sprite = await new SpriteLoader(new DiskAssetFileProvider()).LoadAsync("Hatch", ["default"], null);
        gate.SpawnTwoState(sprite, "default", null, initialOn: false, position: new Vector2D(12, 5), span: 1);
        var world = await EmptyWorld(RowLamp(), gate);
        Assert.IsFalse(gate.IsPassable);
        Assert.IsLessThan(7, LitCells(world).Count);
        gate.SetState(true);
        gate.AdvanceAnimation(10);
        Assert.IsTrue(gate.IsPassable);
        Assert.HasCount(7, LitCells(world));
    }

    [TestMethod]
    public async Task EachSourceIsBlockedIndependently()
    {
        var world = await EmptyWorld(RowLamp(x: 10), RowLamp(x: 14), Wall(12, 5));
        var lit = LitCells(world);
        // x 11 only receives the left lamp and x 13 only the right lamp; each wall face is lit by the lamp it faces.
        Assert.AreEqual(-80, lit[(11, 5)]);
        Assert.AreEqual(-80, lit[(13, 5)]);
        Assert.IsTrue(lit.ContainsKey((12, 5)));
    }

    [TestMethod]
    public async Task LightOrigin_MovesTheSourceWithinItsMask()
    {
        // Seven cells wide with the origin at the mask's right end: only the cells at that end see the wall.
        var world = await EmptyWorld(RowLamp(originX: 3.5), Wall(12, 5));
        CollectionAssert.AreEquivalent(new double[] { 12, 13 }, LitCells(world).Keys.Select(cell => cell.X).ToArray());
    }

    [TestMethod]
    public async Task DynamicBodies_DoNotBlockLight()
    {
        var world = await EmptyWorld(RowLamp());
        world.Objects.Add(world.Player);
        world.Player.Position = new Vector2D(12, 5);
        Assert.IsFalse(world.Player.IsPassable);
        Assert.HasCount(7, LitCells(world));
    }

    [TestMethod]
    public async Task DiagonalRays_ShadowBehindABlockerButNotBesideIt()
    {
        var mask = new byte[5, 5];
        for (var row = 0; row < 5; row++)
        {
            for (var col = 0; col < 5; col++)
            {
                mask[row, col] = 8;
            }
        }
        var lamp = Spawn('*', 1, 1, new Vector2D(20, 10), light: mask, offsetX: -2, offsetY: -2);
        var world = await EmptyWorld(lamp, Wall(21, 10));
        var lit = LitCells(world);
        Assert.IsTrue(lit.ContainsKey((21, 10)), "The face of the blocker is lit.");
        Assert.IsFalse(lit.ContainsKey((22, 10)));
        foreach (var cell in new (double X, double Y)[] { (20, 11), (20, 9), (19, 10), (18, 10), (20, 12), (21, 11) })
        {
            Assert.IsTrue(lit.ContainsKey(cell), $"Cell {cell} should be lit.");
        }
    }

    [TestMethod]
    public async Task GateDaylight_IsBlockedByWallsAndShadowsOnlyBehindThem()
    {
        var provider = new DiskAssetFileProvider();
        var hatchSprite = await new SpriteLoader(provider).LoadAsync("Hatch", ["default"], null);
        var hatch = new Gate2D { LightDirection = new Vector2D(0, 1), LightDepth = 3, LightStrength = 100 };
        hatch.SpawnTwoState(hatchSprite, "default", null, initialOn: true, position: new Vector2D(10, 10), span: 8);
        var floor = Wall(10, 12, width: 8);
        var world = await EmptyWorld(hatch, floor);
        // The floor's top row faces the beam and is lit; the row beyond it is shadow.
        Assert.HasCount(16, LightingRenderer.BuildFrame(world, new Camera(), 60, 20, 1, 1).Daylight);

        floor.IsPassable = true;
        Assert.HasCount(24, LightingRenderer.BuildFrame(world, new Camera(), 60, 20, 1, 1).Daylight);
    }

    [TestMethod]
    public async Task GateDaylight_WideOpeningShadowsOnlyDirectlyBehindAPillar()
    {
        var provider = new DiskAssetFileProvider();
        var hatchSprite = await new SpriteLoader(provider).LoadAsync("Hatch", ["default"], null);
        var hatch = new Gate2D { LightDirection = new Vector2D(0, 1), LightDepth = 3, LightStrength = 100 };
        hatch.SpawnTwoState(hatchSprite, "default", null, initialOn: true, position: new Vector2D(10, 10), span: 8);
        var world = await EmptyWorld(hatch, Wall(13, 12));
        var daylight = LightingRenderer.BuildFrame(world, new Camera(), 60, 20, 1, 1).Daylight;
        Assert.HasCount(23, daylight);
        Assert.IsTrue(daylight.Any(cell => cell.X == 13 && cell.Y == 12));
        Assert.IsFalse(daylight.Any(cell => cell.X == 13 && cell.Y >= 13));
    }

    [TestMethod]
    public async Task LightPassable_True_LetsLightThroughASolidObject()
    {
        var wall = Wall(12, 5);
        wall.LightPassable = true;
        var world = await EmptyWorld(RowLamp(), wall);
        Assert.IsFalse(wall.IsPassable);
        Assert.HasCount(7, LitCells(world));
    }

    [TestMethod]
    public async Task LightPassable_False_BlocksLightEvenWhenPassableOrMovable()
    {
        var bush = Wall(12, 5);
        bush.IsPassable = true;
        bush.LightPassable = false;
        var world = await EmptyWorld(RowLamp(), bush);
        CollectionAssert.AreEquivalent(new double[] { 7, 8, 9, 10, 11, 12 }, LitCells(world).Keys.Select(cell => cell.X).ToArray());

        world.Objects.Remove(bush);
        var crate = new DynamicObject2D();
        crate.Spawn(Sprite('#', 1, 1), "on", 0, new Vector2D(12, 5), new Vector2D(0, 0));
        world.Objects.Add(crate);
        Assert.HasCount(7, LitCells(world));
        crate.LightPassable = false;
        CollectionAssert.AreEquivalent(new double[] { 7, 8, 9, 10, 11, 12 }, LitCells(world).Keys.Select(cell => cell.X).ToArray());
    }

    [TestMethod]
    public async Task LightPassable_IsParsedFromPlacement()
    {
        var provider = new SubWorldOverrideProvider("Kind = StaticObject\nSpan = 3", "Kind = StaticObject\nSpan = 3\nLightPassable = true");
        var world = await World2D.LoadAsync(provider, "AncientWorld", subWorld: 1);
        var slab = world.Objects.Single(item => item.Position.X == 30 && item.Position.Y == 12);
        Assert.IsTrue(slab.LightPassable);
        Assert.IsFalse(slab.IsPassable);
        Assert.IsNull(world.Objects.Single(item => item.Position.X == 5 && item.Position.Y == 8).LightPassable);
    }

    [TestMethod]
    [DataRow("maybe")]
    [DataRow("1")]
    [DataRow("")]
    public async Task LightPassable_InvalidPlacement_IsRejected(string value)
    {
        var provider = new SubWorldOverrideProvider("Kind = StaticObject\nSpan = 3", $"Kind = StaticObject\nSpan = 3\nLightPassable = {value}");
        var error = await Assert.ThrowsExactlyAsync<FormatException>(() => World2D.LoadAsync(provider, "AncientWorld", subWorld: 1));
        Assert.Contains("LightPassable", error.Message);
    }

    [TestMethod]
    public async Task LightOrigin_IsParsedFromSpriteSettings()
    {
        var provider = new SettingsProvider("Torch_settings.ini", "[Light]\nOriginX = 0.5\nOriginY = 1.25");
        var sprite = await new SpriteLoader(provider).LoadAsync("Light/Torch", ["on"], null);
        Assert.AreEqual(0.5, sprite.LightOriginX);
        Assert.AreEqual(1.25, sprite.LightOriginY);

        var defaults = await new SpriteLoader(new DiskAssetFileProvider()).LoadAsync("Light/Torch", ["on"], null);
        Assert.IsNull(defaults.LightOriginX);
        Assert.IsNull(defaults.LightOriginY);
    }

    [TestMethod]
    [DataRow("OriginX", "left")]
    [DataRow("OriginY", "NaN")]
    public async Task LightOrigin_InvalidValue_IsRejected(string key, string value)
    {
        var provider = new SettingsProvider("Torch_settings.ini", $"[Light]\n{key} = {value}");
        var error = await Assert.ThrowsExactlyAsync<FormatException>(() =>
            new SpriteLoader(provider).LoadAsync("Light/Torch", ["on"], null));
        Assert.Contains(key, error.Message);
    }

    [TestMethod]
    public async Task ClipLightOffsets_OverrideTheSpriteWideOffsetsPerClip()
    {
        var sprite = await new SpriteLoader(new DiskAssetFileProvider()).LoadAsync("Light/LightBar", ["on_down", "on_right", "on_left"], null);
        var down = sprite.Clips["on_down"];
        var right = sprite.Clips["on_right"];
        var left = sprite.Clips["on_left"];
        Assert.AreEqual(-5, sprite.LightOffsetXFor(down));
        Assert.AreEqual(1, sprite.LightOffsetYFor(down));
        Assert.AreEqual(2, sprite.LightOffsetXFor(right));
        Assert.AreEqual(-3, sprite.LightOffsetYFor(right));
        Assert.AreEqual(-12, sprite.LightOffsetXFor(left));
    }

    [TestMethod]
    public async Task ClipLightOffsets_FallBackToTheSpriteWideOffsets()
    {
        var provider = new SettingsProvider("Torch_settings.ini", "[Light]\nOffsetX = 3\nOffsetY = 4\n[Light.on]\nOffsetX = -2");
        var sprite = await new SpriteLoader(provider).LoadAsync("Light/Torch", ["on"], null);
        var clip = sprite.Clips["on"];
        Assert.AreEqual(-2, sprite.LightOffsetXFor(clip));
        Assert.AreEqual(4, sprite.LightOffsetYFor(clip));
    }

    [TestMethod]
    [DataRow("OffsetX", "wide")]
    [DataRow("OffsetY", "1.5")]
    public async Task ClipLightOffsets_InvalidValue_IsRejected(string key, string value)
    {
        var provider = new SettingsProvider("Torch_settings.ini", $"[Light.on]\n{key} = {value}");
        var error = await Assert.ThrowsExactlyAsync<FormatException>(() =>
            new SpriteLoader(provider).LoadAsync("Light/Torch", ["on"], null));
        Assert.Contains(key, error.Message);
    }

    [TestMethod]
    public async Task HorizontalLightBar_CastsAStraightShadowAsWideAsTheBlocker()
    {
        var bar = await LightBar("on_down", position: new Vector2D(10, 5), span: 9);
        // Under the bar's left half, so a single light at the bar's middle would slant the shadow.
        var world = await EmptyWorld(bar, Wall(12, 8, width: 3));
        var lit = LitCells(world);
        Assert.IsTrue(lit.ContainsKey((11, 12)));
        Assert.IsFalse(lit.ContainsKey((12, 12)));
        Assert.IsFalse(lit.ContainsKey((13, 12)));
        Assert.IsFalse(lit.ContainsKey((14, 12)));
        Assert.IsTrue(lit.ContainsKey((15, 12)));
        // The slab's own top face stays lit.
        Assert.IsTrue(lit.ContainsKey((13, 8)));
    }

    [TestMethod]
    public async Task VerticalLightBar_CastsAStraightShadowAsTallAsTheBlocker()
    {
        var bar = await LightBar("on_right", position: new Vector2D(10, 5), span: 9);
        // Beside the bar's middle, so a single light at the bar's middle would slant the shadow.
        var world = await EmptyWorld(bar, Wall(13, 8, height: 3));
        var lit = LitCells(world);
        Assert.IsTrue(lit.ContainsKey((19, 7)));
        // The bar smooths vertically, so the lit rows fade a quarter into the shadow's outer half-rows only.
        Assert.IsLessThan(Math.Abs(lit[(19, 7.5)]), Math.Abs(lit[(19, 8)]));
        Assert.IsFalse(lit.ContainsKey((19, 8.5)));
        Assert.IsFalse(lit.ContainsKey((19, 9)));
        Assert.IsFalse(lit.ContainsKey((19, 9.5)));
        Assert.IsFalse(lit.ContainsKey((19, 10)));
        Assert.IsTrue(lit.ContainsKey((19, 10.5)));
        Assert.IsTrue(lit.ContainsKey((19, 11)));
        // The pillar's own near face stays lit.
        Assert.IsTrue(lit.ContainsKey((13, 9)));
    }

    private static async Task<StaticObject2D> LightBar(string clip, Vector2D position, int span)
    {
        var sprite = await new SpriteLoader(new DiskAssetFileProvider()).LoadAsync("Light/LightBar", [clip], null);
        var bar = new StaticObject2D { IsPassable = true };
        bar.Spawn(sprite, clip, 0, position, span);
        return bar;
    }

    [TestMethod]
    public async Task ShippedFlashlight_ShinesFromItsOwnCell()
    {
        var provider = new DiskAssetFileProvider();
        var flashlight = await new SpriteLoader(provider).LoadAsync("Light/Flashlight", ["on_left", "on_right"], null);
        Assert.AreEqual(0.5, flashlight.LightOriginX);
        Assert.AreEqual(0.5, flashlight.LightOriginY);
        var lightBar = await new SpriteLoader(provider).LoadAsync("Light/LightBar", ["on_down", "on_left", "on_right"], null);
        Assert.AreEqual(0.5, lightBar.LightOriginY);
        Assert.AreEqual(1.5, lightBar.LightOriginXFor(lightBar.Clips["on_right"]));
        Assert.AreEqual(0.5, lightBar.LightOriginXFor(lightBar.Clips["on_left"]));
    }

    [TestMethod]
    public async Task ClipLightOrigins_OverrideTheSpriteWideOriginsPerClip()
    {
        var provider = new SettingsProvider("Torch_settings.ini", "[Light]\nOriginX = 3\nOriginY = 4\n[Light.on]\nOriginX = -2.5");
        var sprite = await new SpriteLoader(provider).LoadAsync("Light/Torch", ["on"], null);
        var clip = sprite.Clips["on"];
        Assert.AreEqual(-2.5, sprite.LightOriginXFor(clip));
        Assert.AreEqual(4.0, sprite.LightOriginYFor(clip));
    }

    [TestMethod]
    [DataRow("OriginX", "left")]
    [DataRow("OriginY", "NaN")]
    public async Task ClipLightOrigins_InvalidValue_IsRejected(string key, string value)
    {
        var provider = new SettingsProvider("Torch_settings.ini", $"[Light.on]\n{key} = {value}");
        var error = await Assert.ThrowsExactlyAsync<FormatException>(() =>
            new SpriteLoader(provider).LoadAsync("Light/Torch", ["on"], null));
        Assert.Contains(key, error.Message);
    }
}

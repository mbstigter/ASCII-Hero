using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.Rendering;
using ASCII_Hero.Client.Game.World;

namespace ASCII_Hero.Tests.Rendering;

[TestClass]
public sealed class VerticalSmoothingTests
{
    private sealed class SettingsProvider(string suffix, string text) : IAssetFileProvider
    {
        private readonly DiskAssetFileProvider _disk = new();
        public Task<string?> TryReadTextAsync(string path) => path.EndsWith(suffix, StringComparison.Ordinal)
            ? Task.FromResult<string?>(text) : _disk.TryReadTextAsync(path);
    }

    private static StaticObject2D Lamp(bool smooth, byte[,] light, Vector2D position)
    {
        var sprite = new SpriteAsset
        {
            Name = "TestLamp", EmptyChar = ' ',
            Clips = new Dictionary<string, SpriteClip>
            {
                ["on"] = new()
                {
                    Name = "on", VerticalSmoothing = smooth, Frames = [new SpriteFrame
                    {
                        Chars = new char[,] { { '*' } }, Fore = new char[,] { { ' ' } },
                        Back = new char[,] { { ' ' } }, Light = light
                    }]
                }
            }
        };
        var body = new StaticObject2D();
        body.Spawn(sprite, "on", 0, position);
        return body;
    }

    private static async Task<World2D> EmptyWorld()
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "IndustrialWorld");
        world.Objects.Clear();
        return world;
    }

    [TestMethod]
    public async Task Smoothing_ProducesExactHalfStrengthsAndPreservesIntegratedLight()
    {
        var world = await EmptyWorld();
        world.Objects.Add(Lamp(true, new byte[,] { { 0 }, { 8 }, { 0 } }, new Vector2D(10, 5)));
        var lights = LightingRenderer.BuildFrame(world, new Camera(), 124, 25, 1, 1).Lights;
        CollectionAssert.AreEquivalent(new[]
        {
            new LightingRectangle(10, 5.5, 1, 0.5, -20),
            new LightingRectangle(10, 6, 1, 0.5, -60),
            new LightingRectangle(10, 6.5, 1, 0.5, -60),
            new LightingRectangle(10, 7, 1, 0.5, -20)
        }, lights);
        Assert.AreEqual(-80, lights.Sum(r => r.Lighting * r.Width * r.Height));

        world.Objects.Clear();
        world.Objects.Add(Lamp(false, new byte[,] { { 8 } }, new Vector2D(10, 6)));
        Assert.AreEqual(new LightingRectangle(10, 6, 1, 1, -80),
            Assert.ContainsSingle(LightingRenderer.BuildFrame(world, new Camera(), 124, 25, 1, 1).Lights));
    }

    [TestMethod]
    public async Task Smoothing_MixesWithUnsmoothedColorAndDaylightWithoutChangingTheirRules()
    {
        var world = await EmptyWorld();
        var red = Lamp(true, new byte[,] { { 8 } }, new Vector2D(10, 6));
        red.LightColor = new LightColor(255, 0, 0);
        red.DimLight = 50;
        world.Objects.Add(red);
        world.Objects.Add(Lamp(false, new byte[,] { { 1 } }, new Vector2D(10, 6)));
        var contributions = LightingRenderer.BuildFrame(world, new Camera(), 124, 25, 1, 1);
        contributions.Areas.Add(new LightingRectangle(10, 6, 1, 1, 80));
        contributions.Daylight.Add(new LightingRectangle(10, 6, 1, 1, -60));
        var frame = LightingRenderer.Resolve(contributions);
        var upper = Assert.ContainsSingle(frame.Rectangles.Where(r => r.X == 10 && r.Y == 6));
        Assert.AreEqual(-20, upper.Lighting, 1e-9);
        Assert.AreEqual(new LightColor(255, 64, 64), upper.Color);
        Assert.AreEqual(0.5, upper.Height);
        Assert.IsTrue(frame.Rectangles.All(a => frame.Rectangles.All(b => a == b ||
            a.X + a.Width <= b.X || b.X + b.Width <= a.X || a.Y + a.Height <= b.Y || b.Y + b.Height <= a.Y)));
    }

    [TestMethod]
    public async Task Smoothing_FractionalMovementAndViewportHaloPreserveCoverage()
    {
        var world = await EmptyWorld();
        world.Objects.Add(Lamp(true, new byte[,] { { 8 } }, new Vector2D(10.5, 5.5)));
        var full = LightingRenderer.BuildFrame(world, new Camera(), 124, 25, 1, 1).Lights;
        Assert.AreEqual(-80, full.Sum(r => r.Lighting * r.Width * r.Height), 1e-9);
        var camera = new Camera();
        camera.SnapTo(new Vector2D(12.75, 8.75), Vector2D.Zero,
            world.WidthCells, world.HeightCells, 4, 4);
        Assert.AreEqual(new Vector2D(10.75, 6.75), camera.Position);
        var clipped = LightingRenderer.BuildFrame(world, camera, 4, 4, 1, 1).Lights;
        var expected = full.Where(r => r.X + r.Width > 10.75 && r.Y + r.Height > 6.75)
            .Select(r => r with
            {
                X = Math.Max(r.X, 10.75) - 10.75, Y = Math.Max(r.Y, 6.75) - 6.75,
                Width = r.X + r.Width - Math.Max(r.X, 10.75),
                Height = r.Y + r.Height - Math.Max(r.Y, 6.75)
            }).ToArray();
        CollectionAssert.AreEquivalent(expected, clipped);
        Assert.IsNotEmpty(clipped);
    }

    [TestMethod]
    [DataRow(1, 0)]
    [DataRow(-1, 0)]
    [DataRow(0, 1)]
    [DataRow(0, -1)]
    public async Task GateSmoothing_UsesSameFilterInEveryDirection(int x, int y)
    {
        var world = await EmptyWorld();
        var sprite = await new SpriteLoader(new DiskAssetFileProvider()).LoadAsync("Hatch", ["default"], null);
        var gate = new Gate2D { LightDirection = new Vector2D(x, y), LightDepth = 3, LightStrength = 80 };
        gate.SpawnTwoState(sprite, "default", null, initialOn: true, position: new Vector2D(20, 10), span: 4);
        world.Objects.Add(gate);
        var baseline = LightingRenderer.BuildFrame(world, new Camera(), 124, 25, 1, 1).Daylight;
        Assert.IsFalse(gate.VerticalSmoothing);
        gate.VerticalSmoothing = true;
        var smoothed = LightingRenderer.BuildFrame(world, new Camera(), 124, 25, 1, 1).Daylight;
        Assert.AreEqual(baseline.Sum(r => r.Lighting * r.Width * r.Height),
            smoothed.Sum(r => r.Lighting * r.Width * r.Height), 1e-9);
        foreach (var cell in smoothed)
        {
            var row = Math.Floor(cell.Y);
            var neighbor = cell.Y == row ? row - 1 : row + 1;
            var currentStrength = baseline.Where(r => r.X == cell.X && r.Y == row).Sum(r => r.Lighting);
            var neighborStrength = baseline.Where(r => r.X == cell.X && r.Y == neighbor).Sum(r => r.Lighting);
            Assert.AreEqual(0.75 * currentStrength + 0.25 * neighborStrength, cell.Lighting, 1e-9);
            Assert.AreEqual(0.5, cell.Height);
        }
    }

    private sealed class FacingProvider(string settings) : IAssetFileProvider
    {
        public Task<string?> TryReadTextAsync(string path) => Task.FromResult<string?>(
            path.EndsWith("_settings.ini", StringComparison.Ordinal) ? settings :
            path.EndsWith("_characters.txt", StringComparison.Ordinal) ? "*\n//end" :
            path.EndsWith("_light.txt", StringComparison.Ordinal) ? "8\n//end" : null);
    }

    private static readonly string[] FacingClips =
        ["on", "on_idle", "on_left", "on_right", "on_up", "on_down", "on_left_extra", "on_carried_idle", "on_carried_left", "on_carried_right", "on_carried_up", "on_carried_down"];

    [TestMethod]
    [DataRow("")]
    [DataRow("[Light]\nVerticalSmoothing = ")]
    public async Task SpriteSmoothing_OmittedOrEmptyDefaultsOff(string settings)
    {
        var sprite = await new SpriteLoader(new FacingProvider(settings)).LoadAsync("Lamp", FacingClips, null);
        Assert.IsTrue(sprite.Clips.Values.All(clip => !clip.VerticalSmoothing));
    }

    [TestMethod]
    [DataRow("lEfT, RIGHT", false, true, true, false, false)]
    [DataRow("Idle, UP, down", true, false, false, true, true)]
    [DataRow("left,LEFT", false, true, false, false, false)]
    public async Task SpriteSmoothing_ResolvesOnlyListedFinalSuffixes(string list, bool idle, bool left, bool right, bool up, bool down)
    {
        var sprite = await new SpriteLoader(new FacingProvider($"[Light]\nVerticalSmoothing = {list}"))
            .LoadAsync("Lamp", FacingClips, null);
        var world = await EmptyWorld();
        var lamp = new StaticObject2D();
        lamp.Spawn(sprite, "on", 0, new Vector2D(10, 6));
        world.Objects.Add(lamp);
        foreach (var (name, expected) in new[]
        {
            ("on", false), ("on_left_extra", false), ("on_idle", idle), ("on_left", left),
            ("on_right", right), ("on_up", up), ("on_down", down),
            ("on_carried_idle", idle), ("on_carried_left", left), ("on_carried_right", right),
            ("on_carried_up", up), ("on_carried_down", down)
        })
        {
            lamp.SetClip(name);
            Assert.AreEqual(expected, lamp.Clip.VerticalSmoothing, name);
            var lights = LightingRenderer.BuildFrame(world, new Camera(), 124, 25, 1, 1).Lights;
            if (expected)
            {
                Assert.HasCount(4, lights, name);
                Assert.IsTrue(lights.All(r => r.Height == 0.5), name);
                Assert.AreEqual(-60, Assert.ContainsSingle(lights.Where(r => r.Y == 6)).Lighting);
            }
            else
            {
                Assert.AreEqual(new LightingRectangle(10, 6, 1, 1, -80), Assert.ContainsSingle(lights), name);
            }
        }
    }

    [TestMethod]
    [DataRow("true")]
    [DataRow("false")]
    [DataRow("0")]
    [DataRow("1")]
    [DataRow("Maybe")]
    [DataRow("Left, invalid")]
    [DataRow("Left,")]
    [DataRow(",Right")]
    [DataRow("Left,,Right")]
    public async Task SpriteSmoothing_RejectsInvalidLists(string value)
    {
        var error = await Assert.ThrowsExactlyAsync<FormatException>(() =>
            new SpriteLoader(new FacingProvider($"[Light]\nVerticalSmoothing = {value}")).LoadAsync("Lamp", ["on"], null));
        Assert.Contains("VerticalSmoothing", error.Message);
        Assert.Contains("[Light]", error.Message);
    }

    [TestMethod]
    [DataRow("on", "false")]
    [DataRow("unloaded", "true")]
    [DataRow("ON_LEFT", "")]
    public async Task SpriteSmoothing_RejectsAllPerClipOverrides(string clip, string value)
    {
        var error = await Assert.ThrowsExactlyAsync<FormatException>(() =>
            new SpriteLoader(new FacingProvider($"[Light]\nVerticalSmoothing = Left\n[light.{clip}]\nVerticalSmoothing = {value}"))
                .LoadAsync("Lamp", ["on"], null));
        Assert.Contains($"light.{clip}", error.Message);
        Assert.Contains("VerticalSmoothing", error.Message);
        Assert.Contains("not supported", error.Message);
    }

    [TestMethod]
    public async Task Smoothing_ConstantInteriorRetainsBrightnessAndWorldEdgesClipFringe()
    {
        var world = await EmptyWorld();
        world.Objects.Add(Lamp(true, new byte[,] { { 8 }, { 8 }, { 8 } }, new Vector2D(10, 0)));
        var lights = LightingRenderer.BuildFrame(world, new Camera(), 124, 25, 1, 1).Lights;
        Assert.HasCount(7, lights);
        Assert.IsTrue(lights.All(r => r.Y >= 0 && r.Height == 0.5));
        Assert.AreEqual(-80, Assert.ContainsSingle(lights.Where(r => r.Y == 1)).Lighting);
        Assert.AreEqual(-80, Assert.ContainsSingle(lights.Where(r => r.Y == 1.5)).Lighting);
        Assert.AreEqual(-20, Assert.ContainsSingle(lights.Where(r => r.Y == 3)).Lighting);
    }

    [TestMethod]
    public async Task GateSmoothing_LoadsFlagsAndRejectsInvalidOrMisplacedSettings()
    {
        var disk = new DiskAssetFileProvider();
        const string path = "Assets/Worlds/AncientWorld/1/AncientWorld_1_objects.ini";
        var text = (await disk.TryReadTextAsync(path))!;
        var world = await World2D.LoadAsync(disk, "AncientWorld", subWorld: 1);
        Assert.HasCount(3, world.Objects.OfType<Gate2D>().Where(g => g.LightDirection is not null));
        Assert.IsTrue(world.Objects.OfType<Gate2D>().Where(g => g.LightDirection is not null).All(g => g.VerticalSmoothing));
        var disabled = await World2D.LoadAsync(new SettingsProvider("AncientWorld_1_objects.ini",
            text.Replace("VerticalSmoothing = true", "VerticalSmoothing = false", StringComparison.Ordinal)),
            "AncientWorld", subWorld: 1);
        Assert.IsTrue(disabled.Objects.OfType<Gate2D>().All(g => !g.VerticalSmoothing));
        var malformed = await Assert.ThrowsExactlyAsync<FormatException>(() => World2D.LoadAsync(
            new SettingsProvider("AncientWorld_1_objects.ini",
                text.Replace("VerticalSmoothing = true", "VerticalSmoothing = Maybe", StringComparison.Ordinal)),
            "AncientWorld", subWorld: 1));
        Assert.Contains("VerticalSmoothing", malformed.Message);
        var misplaced = await Assert.ThrowsExactlyAsync<FormatException>(() => World2D.LoadAsync(
            new SettingsProvider("AncientWorld_1_objects.ini",
                text.Replace("Kind = StaticObject", "Kind = StaticObject\nVerticalSmoothing = true", StringComparison.Ordinal)),
            "AncientWorld", subWorld: 1));
        Assert.Contains("VerticalSmoothing", misplaced.Message);
        var playerSetting = await Assert.ThrowsExactlyAsync<FormatException>(() => World2D.LoadAsync(
            new SettingsProvider("AncientWorld_1_objects.ini",
                text.Replace("Kind = Player", "Kind = Player\nVerticalSmoothing = true", StringComparison.Ordinal)),
            "AncientWorld", subWorld: 1));
        Assert.Contains("VerticalSmoothing", playerSetting.Message);
        var missingBeam = await Assert.ThrowsExactlyAsync<FormatException>(() => World2D.LoadAsync(
            new SettingsProvider("AncientWorld_1_objects.ini",
                text.Replace("LightDirection = Down", "", StringComparison.Ordinal)),
            "AncientWorld", subWorld: 1));
        Assert.Contains("LightDirection", missingBeam.Message);
    }
}

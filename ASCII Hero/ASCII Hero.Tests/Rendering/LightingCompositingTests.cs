using System.Text.Json;
using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.Rendering;
using ASCII_Hero.Client.Game.World;

namespace ASCII_Hero.Tests.Rendering;

[TestClass]
public sealed class LightingCompositingTests
{
    [TestMethod]
    [DataRow(0, 0, 0)]
    [DataRow(80, 0, 80)]
    [DataRow(100, 0, 100)]
    [DataRow(0, 100, -50)]
    [DataRow(80, 100, -50)]
    [DataRow(100, 100, -50)]
    [DataRow(0, 50, -25)]
    [DataRow(80, 50, 15)]
    [DataRow(100, 50, 25)]
    [DataRow(-60, 0, -60)]
    [DataRow(-60, 100, -100)]
    [DataRow(-20, 50, -45)]
    public void Resolve_SeparatesDarknessRemovalAndGlow(double area, double strength, double expected)
    {
        var contributions = new LightingContributions();
        contributions.Areas.Add(new LightingRectangle(0, 0, 16, 32, area));
        contributions.Lights.Add(new LightingRectangle(0, 0, 16, 32, -strength));

        var frame = LightingRenderer.Resolve(contributions);

        if (expected == 0)
        {
            Assert.IsEmpty(frame.Rectangles);
        }
        else
        {
            Assert.AreEqual(new LightingRectangle(0, 0, 16, 32, expected), Assert.ContainsSingle(frame.Rectangles));
        }
    }

    [TestMethod]
    [DataRow(-25, -25, 15)]
    [DataRow(-50, -50, -50)]
    [DataRow(-100, -100, -50)]
    public void Resolve_AddsSourcesBeforeSaturation(double first, double second, double expected)
    {
        var contributions = new LightingContributions();
        contributions.Areas.Add(new LightingRectangle(0, 0, 16, 32, 80));
        contributions.Lights.Add(new LightingRectangle(0, 0, 16, 32, first));
        contributions.Lights.Add(new LightingRectangle(0, 0, 16, 32, second));
        Assert.AreEqual(expected, Assert.ContainsSingle(LightingRenderer.Resolve(contributions).Rectangles).Lighting);
    }

    [TestMethod]
    [DataRow(0, 100, 0, 0)]
    [DataRow(0, 200, 0, 0)]
    [DataRow(80, 50, 0, 40)]
    [DataRow(80, 100, 0, 0)]
    [DataRow(100, 200, 0, 0)]
    [DataRow(-20, 100, 0, -20)]
    [DataRow(-60, 200, 0, -60)]
    [DataRow(80, 25, 25, 27.5)]
    [DataRow(80, 50, 50, -25)]
    [DataRow(80, 100, 50, -25)]
    [DataRow(0, 100, 50, -25)]
    [DataRow(-20, 100, 50, -45)]
    [DataRow(80, 100, 200, -50)]
    public void Resolve_DaylightRemovesDarknessButOnlyEmittedLightAddsGlow(
        double area, double daylight, double emitted, double expected)
    {
        var contributions = new LightingContributions();
        contributions.Areas.Add(new LightingRectangle(0, 0, 16, 32, area));
        contributions.Daylight.Add(new LightingRectangle(0, 0, 16, 32, -daylight));
        contributions.Lights.Add(new LightingRectangle(0, 0, 16, 32, -emitted));

        var frame = LightingRenderer.Resolve(contributions);

        if (expected == 0)
        {
            Assert.IsEmpty(frame.Rectangles);
        }
        else
        {
            Assert.AreEqual(new LightingRectangle(0, 0, 16, 32, expected), Assert.ContainsSingle(frame.Rectangles));
        }
    }

    [TestMethod]
    [DataRow(0, 100, 1, 0, 0)]
    [DataRow(80, 50, 1, 40, 60)]
    [DataRow(80, 100, 1, 0, 40)]
    [DataRow(100, 100, 2, 0, 0)]
    [DataRow(-20, 100, 1, -20, -20)]
    public async Task BuildOverlay_GatesAdmitDaylightWithoutGlow(
        double area, double strength, int gateCount, double firstRow, double secondRow)
    {
        var provider = new DiskAssetFileProvider();
        var world = await World2D.LoadAsync(provider, "DoorsAndHatches");
        var sprite = await new SpriteLoader(provider).LoadAsync("Hatch", ["default"], null);
        world.Objects.Clear();
        world.Objects.Add(new LightingArea2D(position: new Vector2D(10, 11), width: 8, height: 2,
            lighting: area, initialOn: true));
        for (var index = 0; index < gateCount; index++)
        {
            var gate = new Gate2D { LightDirection = new Vector2D(0, 1), LightDepth = 2, LightStrength = strength };
            gate.SpawnTwoState(sprite, "default", null, initialOn: true, position: new Vector2D(10, 10), span: 8);
            world.Objects.Add(gate);
        }

        var contributions = LightingRenderer.BuildFrame(world, new Camera(), 60, 20, 1, 1);
        Assert.IsEmpty(contributions.Lights);
        Assert.HasCount(16, contributions.Daylight);
        var frame = LightingRenderer.BuildOverlay(world, new Camera(), 60, 20, 1, 1);
        Assert.HasCount((firstRow == 0 ? 0 : 8) + (secondRow == 0 ? 0 : 8), frame.Rectangles);
        foreach (var cell in contributions.Daylight)
        {
            var expected = cell.Y == 11 ? firstRow : secondRow;
            var actual = frame.Rectangles.Where(rectangle => rectangle.X == cell.X && rectangle.Y == cell.Y).ToList();
            if (expected == 0)
            {
                Assert.IsEmpty(actual);
            }
            else
            {
                Assert.AreEqual(cell with { Lighting = expected }, Assert.ContainsSingle(actual));
            }
        }
    }

    [TestMethod]
    public async Task BuildOverlay_LampOverlappingGateRetainsOnlyItsOwnGlow()
    {
        var provider = new DiskAssetFileProvider();
        var world = await World2D.LoadAsync(provider, "DoorsAndHatches");
        var hatch = await new SpriteLoader(provider).LoadAsync("Hatch", ["default"], null);
        var gate = new Gate2D { LightDirection = new Vector2D(0, 1), LightDepth = 2, LightStrength = 100 };
        gate.SpawnTwoState(hatch, "default", null, initialOn: true, position: new Vector2D(10, 10), span: 8);
        var lampSprite = new SpriteAsset
        {
            Name = "Lamp",
            EmptyChar = ' ',
            Clips = new Dictionary<string, SpriteClip>
            {
                ["default"] = new()
                {
                    Name = "default",
                    Frames = [new SpriteFrame
                    {
                        Chars = new char[,] { { '*' } },
                        Fore = new char[,] { { ' ' } },
                        Back = new char[,] { { ' ' } },
                        Light = new byte[,] { { 5 } },
                    }],
                },
            },
        };
        var lamp = new StaticObject2D();
        lamp.Spawn(lampSprite, "default", 0, new Vector2D(10, 11));
        world.Objects.Clear();
        world.Objects.Add(new LightingArea2D(position: new Vector2D(10, 11), width: 8, height: 2,
            lighting: 80, initialOn: true));
        world.Objects.Add(gate);
        world.Objects.Add(lamp);

        var frame = LightingRenderer.BuildOverlay(world, new Camera(), 60, 20, 1, 1);
        Assert.HasCount(9, frame.Rectangles);
        Assert.AreEqual(new LightingRectangle(10, 11, 1, 1, -25),
            Assert.ContainsSingle(frame.Rectangles.Where(rectangle => rectangle.Y == 11)));
        foreach (var rectangle in frame.Rectangles.Where(rectangle => rectangle.Y == 12))
        {
            Assert.AreEqual(40, rectangle.Lighting);
        }

        gate.SetState(false);
        gate.AdvanceAnimation(1);
        var closed = LightingRenderer.BuildOverlay(world, new Camera(), 60, 20, 1, 1);
        Assert.AreEqual(15, Assert.ContainsSingle(closed.Rectangles.Where(rectangle => rectangle.X == 10 && rectangle.Y == 11)).Lighting);
        world.Objects.Remove(lamp);
        Assert.AreEqual(new LightingRectangle(10, 11, 8, 2, 80),
            Assert.ContainsSingle(LightingRenderer.BuildOverlay(world, new Camera(), 60, 20, 1, 1).Rectangles));
    }

    [TestMethod]
    public void Resolve_ColoredSourcesMixByStrengthAndWhiteRemainsUnchanged()
    {
        var contributions = new LightingContributions();
        contributions.Lights.Add(new LightingRectangle(0, 0, 1, 1, -25, new LightColor(255, 0, 0)));
        contributions.Lights.Add(new LightingRectangle(0, 0, 1, 1, -75, new LightColor(0, 0, 255)));
        var mixed = Assert.ContainsSingle(LightingRenderer.Resolve(contributions).Rectangles);
        Assert.AreEqual(-50, mixed.Lighting);
        Assert.AreEqual(0.5, mixed.Opacity);
        Assert.AreEqual(new LightColor(64, 0, 191), mixed.Color);
        contributions.Lights.Reverse();
        Assert.AreEqual(mixed, Assert.ContainsSingle(LightingRenderer.Resolve(contributions).Rectangles));
        contributions.Lights.Clear();
        contributions.Lights.Add(new LightingRectangle(0, 0, 1, 1, -100, new LightColor(255, 255, 255)));
        Assert.AreEqual(new LightingRectangle(0, 0, 1, 1, -50), Assert.ContainsSingle(LightingRenderer.Resolve(contributions).Rectangles));
        contributions.Lights.Clear();
        contributions.Lights.Add(new LightingRectangle(0, 0, 1, 1, -100, new LightColor(255, 0, 0)));
        contributions.Lights.Add(new LightingRectangle(0, 0, 1, 1, -100));
        var saturated = Assert.ContainsSingle(LightingRenderer.Resolve(contributions).Rectangles);
        Assert.AreEqual(-50, saturated.Lighting);
        Assert.AreEqual(0.5, saturated.Opacity);
        Assert.AreEqual(new LightColor(255, 128, 128), saturated.Color);
    }

    [TestMethod]
    public void Resolve_ColoredGlowSurvivesDarknessAndDaylightDoesNotTint()
    {
        var contributions = new LightingContributions();
        contributions.Areas.Add(new LightingRectangle(0, 0, 1, 1, 80));
        contributions.Lights.Add(new LightingRectangle(0, 0, 1, 1, -50, new LightColor(255, 0, 0)));
        var dark = Assert.ContainsSingle(LightingRenderer.Resolve(contributions).Rectangles);
        Assert.AreEqual(15, dark.Lighting);
        Assert.AreEqual(0.3625, dark.Opacity!.Value, 1e-9);
        Assert.AreEqual(new LightColor(176, 0, 0), dark.Color);
        contributions.Daylight.Add(new LightingRectangle(0, 0, 1, 1, -50));
        var daylight = Assert.ContainsSingle(LightingRenderer.Resolve(contributions).Rectangles);
        Assert.AreEqual(-25, daylight.Lighting);
        Assert.AreEqual(0.25, daylight.Opacity);
        Assert.AreEqual(new LightColor(255, 0, 0), daylight.Color);
        contributions.Lights.Clear();
        Assert.AreEqual(new LightingRectangle(0, 0, 1, 1, 40), Assert.ContainsSingle(LightingRenderer.Resolve(contributions).Rectangles));
    }

    [TestMethod]
    public void Resolve_AreaMaximaRemainIndependentOfSourceOrder()
    {
        var contributions = new LightingContributions();
        foreach (var value in new[] { 20, 80, -10, -20 })
        {
            contributions.Areas.Add(new LightingRectangle(0, 0, 16, 32, value));
        }
        contributions.Lights.Add(new LightingRectangle(0, 0, 16, 32, -50));
        Assert.AreEqual(5, Assert.ContainsSingle(LightingRenderer.Resolve(contributions).Rectangles).Lighting);
        contributions.Areas.Reverse();
        Assert.AreEqual(5, Assert.ContainsSingle(LightingRenderer.Resolve(contributions).Rectangles).Lighting);
    }

    [TestMethod]
    public void Resolve_PartitionsPartialRectanglesWithoutOverlappingOrLightingGaps()
    {
        var contributions = new LightingContributions();
        contributions.Areas.Add(new LightingRectangle(0, 0, 32, 32, 80));
        contributions.Lights.Add(new LightingRectangle(8.5, 0, 16, 16.25, -50));
        var frame = LightingRenderer.Resolve(contributions);
        Assert.HasCount(6, frame.Rectangles);
        Assert.AreEqual(32 * 32, frame.Rectangles.Sum(rectangle => rectangle.Width * rectangle.Height));
        foreach (var rectangle in frame.Rectangles)
        {
            Assert.AreEqual(rectangle.X == 8.5 && rectangle.Y == 0 ? 15 : 80, rectangle.Lighting);
            foreach (var other in frame.Rectangles.Where(other => other != rectangle))
            {
                Assert.IsFalse(rectangle.X < other.X + other.Width && rectangle.X + rectangle.Width > other.X
                    && rectangle.Y < other.Y + other.Height && rectangle.Y + rectangle.Height > other.Y);
            }
        }
    }

    [TestMethod]
    public void Resolve_SignedAreasCancelAndEmptyFramesDoNotRetainLighting()
    {
        var contributions = new LightingContributions();
        contributions.Areas.Add(new LightingRectangle(0, 0, 16, 32, 80));
        contributions.Areas.Add(new LightingRectangle(0, 0, 16, 32, -80));
        Assert.IsEmpty(LightingRenderer.Resolve(contributions).Rectangles);
        contributions.Lights.Add(new LightingRectangle(0, 0, 16, 32, -50));
        Assert.AreEqual(-25, Assert.ContainsSingle(LightingRenderer.Resolve(contributions).Rectangles).Lighting);
        Assert.IsEmpty(LightingRenderer.Resolve(new LightingContributions()).Rectangles);
    }

    [TestMethod]
    public async Task BuildOverlay_CurrentTorchesAreHalfStrengthAndOnlyResolvedRectanglesCrossInterop()
    {
        foreach (var subWorld in new[] { 0, 1 })
        {
            var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "AncientWorld", subWorld: subWorld);
            var torches = world.Objects.Where(body => body.Sprite.Name == "Light/Torch").ToList();
            Assert.IsNotEmpty(torches);
            foreach (var torch in torches)
            {
                Assert.AreEqual(50, torch.DimLight);
            }
            var frame = LightingRenderer.BuildOverlay(world, new Camera(), 124, 25, 16, 32);
            Assert.IsNotEmpty(frame.Rectangles);
            using var json = JsonDocument.Parse(JsonSerializer.Serialize(frame, JsonSerializerOptions.Web));
            Assert.IsTrue(json.RootElement.TryGetProperty("rectangles", out _));
            Assert.IsFalse(json.RootElement.TryGetProperty("areas", out _));
            Assert.IsFalse(json.RootElement.TryGetProperty("lights", out _));
            Assert.IsFalse(json.RootElement.TryGetProperty("daylight", out _));
        }
    }
}

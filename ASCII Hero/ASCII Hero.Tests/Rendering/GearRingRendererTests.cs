using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.Browser;
using ASCII_Hero.Client.Game.Menu;
using ASCII_Hero.Client.Game.Rendering;
using ASCII_Hero.Client.Game.World;

namespace ASCII_Hero.Tests.Rendering;

[TestClass]
public sealed class GearRingRendererTests
{
    [TestMethod]
    [DataRow(ResourceDisplay.Percent, 0.0, "100%")]
    [DataRow(ResourceDisplay.Percent, 25.1, "75%")]
    [DataRow(ResourceDisplay.Percent, 100.0, "0%")]
    [DataRow(ResourceDisplay.Amount, 25.125, "74.88")]
    [DataRow(ResourceDisplay.Amount, 100.0, "0")]
    public void AddRing_UsesSameResourceValueAsGearBox(ResourceDisplay display, double consumed, string expected)
    {
        var gear = MakeContainer(display, consumed);
        var input = new InputState();
        input.KeyDown("Tab");
        var ring = new GearRingScreen();
        ring.Open([gear], gear, input);
        ring.Update(input, GearRingScreen.OpenSeconds);

        Assert.AreEqual(expected, UIRenderer.FormatGearResource(gear));
        Assert.AreEqual($" x1 ({expected}) ", RenderCaption(ring, $" x1 ({expected}) ".Length));
    }

    [TestMethod]
    public void AddRing_CountModeAndEmptySlotShowOnlyCount()
    {
        var container = MakeContainer(ResourceDisplay.Count, 50);
        var empty = new Gear2D("Empty", 'e');
        var input = new InputState();
        input.KeyDown("Tab");
        var ring = new GearRingScreen();
        ring.Open([container, empty], container, input);
        ring.Update(input, GearRingScreen.OpenSeconds);

        Assert.IsNull(UIRenderer.FormatGearResource(container));
        Assert.AreEqual(" x1 ", RenderCaption(ring, 4));
        input.KeyDown("Digit2");
        ring.Update(input, 0.01);
        Assert.IsNull(UIRenderer.FormatGearResource(empty));
        Assert.AreEqual(" x0 ", RenderCaption(ring, 4));
    }

    [TestMethod]
    public void AddRing_NonResourceGearShowsOnlyCount()
    {
        var gear = new Gear2D("Key", 'k');
        gear.Add(new Key2D());
        var input = new InputState();
        input.KeyDown("Tab");
        var ring = new GearRingScreen();
        ring.Open([gear], gear, input);
        ring.Update(input, GearRingScreen.OpenSeconds);

        Assert.IsNull(UIRenderer.FormatGearResource(gear));
        Assert.AreEqual(" x1 ", RenderCaption(ring, 4));
    }

    [TestMethod]
    public void AddRing_ChangingHighlightShowsThatSlotsResource()
    {
        var percent = MakeContainer(ResourceDisplay.Percent, 25);
        var amount = MakeContainer(ResourceDisplay.Amount, 90);
        var input = new InputState();
        input.KeyDown("Tab");
        var ring = new GearRingScreen();
        ring.Open([percent, amount], percent, input);
        ring.Update(input, GearRingScreen.OpenSeconds);
        Assert.AreEqual(" x1 (75%) ", RenderCaption(ring, 10));

        input.KeyDown("Digit2");
        ring.Update(input, 0.01);

        Assert.AreEqual(" x1 (10) ", RenderCaption(ring, 9));
    }

    [TestMethod]
    public void AddRing_BackdropsCoverSlotCenterAndNameWithoutChangingGlyphs()
    {
        var gear = new Gear2D("Key", 'k');
        var input = new InputState();
        input.KeyDown("Tab");
        var ring = new GearRingScreen();
        ring.Open([gear], gear, input);
        ring.Update(input, GearRingScreen.OpenSeconds);
        var renderer = new GearRingRenderer();
        var glyphs = new List<Glyph>();
        var backdrop = new LightingFrame();
        renderer.AddRing(glyphs, ring, 40, 12, "dark", "normal", "light", "normal", "background", null,
            80, 25, 8, 16, backdrop, 60);

        CollectionAssert.AreEqual(new[]
        {
            new LightingRectangle(304, 112, 40, 48, 60),
            new LightingRectangle(296, 192, 56, 64, 60),
            new LightingRectangle(304, 208, 40, 16, 60)
        }, backdrop.Rectangles.ToArray());
        Assert.IsTrue(glyphs.All(glyph => glyph.BackColor is null));
        var disabled = new LightingFrame();
        renderer.AddRing(new List<Glyph>(), ring, 40, 12, "dark", "normal", "light", "normal", "background", null,
            80, 25, 8, 16, disabled, 0);
        Assert.IsEmpty(disabled.Rectangles);
    }

    [TestMethod]
    public void AddRing_LongResourceCounterGetsExtensionWithoutResizingCenter()
    {
        var gear = MakeContainer(ResourceDisplay.Percent, 0);
        var input = new InputState();
        input.KeyDown("Tab");
        var ring = new GearRingScreen();
        ring.Open([gear], gear, input);
        ring.Update(input, GearRingScreen.OpenSeconds);
        var backdrop = new LightingFrame();
        var glyphs = new List<Glyph>();
        new GearRingRenderer().AddRing(glyphs, ring, 40, 12, "dark", "normal", "light", "normal", "background", null,
            80, 25, 8, 16, backdrop, 60);

        CollectionAssert.AreEqual(new[]
        {
            new LightingRectangle(304, 112, 40, 48, 60),
            new LightingRectangle(296, 192, 56, 64, 60),
            new LightingRectangle(280, 208, 88, 16, 60),
            new LightingRectangle(280, 224, 88, 16, 60)
        }, backdrop.Rectangles.ToArray());
        Assert.AreEqual(" x1 (100%) ", new string(glyphs.TakeLast(11).Select(glyph => glyph.Character).ToArray()));
    }

    private static Gear2D MakeContainer(ResourceDisplay display, double consumed)
    {
        var frame = new SpriteFrame { Chars = new[,] { { 'x' } }, Fore = new[,] { { ' ' } }, Back = new[,] { { ' ' } } };
        var clip = new SpriteClip { Name = "default", Frames = [frame] };
        var sprite = new SpriteAsset
        {
            Name = "Container",
            EmptyChar = ' ',
            Clips = new Dictionary<string, SpriteClip> { ["default"] = clip },
            Resource = new ResourceDefinition(100, display)
        };
        var item = new Collectable2D();
        item.Spawn(sprite, "default", 0, default, CollectableType.Container);
        item.Resource!.Consume(consumed);
        var gear = new Gear2D("Container", 'c');
        gear.Add(item);
        return gear;
    }

    private static string RenderCaption(GearRingScreen ring, int length)
    {
        var glyphs = new List<Glyph>();
        new GearRingRenderer().AddRing(glyphs, ring, originCol: 40, originRow: 12,
            darkColor: "dark", color: "normal", lightColor: "light",
            interfaceForegroundColor: "normal", interfaceBackgroundColor: "background", backColor: null,
            viewportWidthCells: 80, viewportHeightCells: 25, cellWidthPixels: 8, cellHeightPixels: 16);
        return string.Concat(glyphs.TakeLast(length).Select(glyph => glyph.Character));
    }
}

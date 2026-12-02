using ASCII_Hero.Client.Game.Rendering;

namespace ASCII_Hero.Tests.Rendering;

[TestClass]
public sealed class InterfaceBackdropTests
{
    [TestMethod]
    public void AddBackdrop_UsesScreenPixelsAndOmitsZeroStrength()
    {
        var backdrop = new LightingFrame();
        UIRenderer.AddBackdrop(backdrop, 2, 3, 5, 4, 0, 8, 16);
        Assert.IsEmpty(backdrop.Rectangles);
        UIRenderer.AddBackdrop(backdrop, 2, 3, 5, 4, 60, 8, 16);
        Assert.AreEqual(new LightingRectangle(16, 48, 40, 64, 60), Assert.ContainsSingle(backdrop.Rectangles));
    }

    [TestMethod]
    public void Message_BackdropOnlyAppearsWithSettledBox()
    {
        var renderer = new EndScreenRenderer();
        var backdrop = new LightingFrame();
        var glyphs = new List<Glyph>();
        renderer.AddMessage(glyphs, "Exit Game?", "dark", "normal", "light", null, 0,
            80, 25, 8, 16, backdrop, 60);
        Assert.IsEmpty(backdrop.Rectangles);

        glyphs.Clear();
        renderer.AddMessage(glyphs, "Exit Game?", "dark", "normal", "light", null, 1,
            80, 25, 8, 16, backdrop, 60);
        Assert.AreEqual(new LightingRectangle(264, 176, 112, 48, 60), Assert.ContainsSingle(backdrop.Rectangles));
        Assert.IsTrue(glyphs.All(glyph => glyph.BackColor is null));
        Assert.AreEqual(" Exit Game? ", new string(glyphs.TakeLast(12).Select(glyph => glyph.Character).ToArray()));
    }
}

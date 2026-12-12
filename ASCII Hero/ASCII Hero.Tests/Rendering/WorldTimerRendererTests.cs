using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.Rendering;
using ASCII_Hero.Client.Game.World;

namespace ASCII_Hero.Tests.Rendering;

[TestClass]
public sealed class WorldTimerRendererTests
{
    private static readonly ColorTints Colors = new("dark", "normal", "light");

    [TestMethod]
    public void MissingTimer_DrawsNothing()
    {
        var glyphs = new List<Glyph>();
        var backdrop = new LightingFrame();
        new WorldTimerRenderer().AddTimer(glyphs, backdrop, null, 80, Colors, 25, 8, 16);
        Assert.IsEmpty(glyphs);
        Assert.IsEmpty(backdrop.Rectangles);
    }

    [TestMethod]
    [DataRow(0.0, "─┐ ", "01:05")]
    [DataRow(0.25, "─┐ ", "01:05")]
    [DataRow(0.5, "─┘ ", "01:05")]
    [DataRow(1.0, " └─", "01:04")]
    [DataRow(1.5, " ┌─", "01:04")]
    [DataRow(2.0, "─┐ ", "01:03")]
    [DataRow(65.0, " └─", "00:00")]
    public void Timer_DrawsGearSizedBoxWithRotatingIconAndPaddedTime(double elapsed, string icon, string time)
    {
        var timer = new WorldTimer(65);
        timer.Advance(elapsed);
        var glyphs = new List<Glyph>();
        var backdrop = new LightingFrame();
        new WorldTimerRenderer().AddTimer(glyphs, backdrop, timer, 80, Colors, 25, 8, 16);

        Assert.AreEqual(new LightingRectangle(72 * 8, 16, 7 * 8, 4 * 16, 25), Assert.ContainsSingle(backdrop.Rectangles));
        Assert.AreEqual(icon, new string([.. glyphs.Where(glyph => glyph.PixelY == 2 * 16 && glyph.PixelX >= 74 * 8 && glyph.PixelX <= 76 * 8)
            .OrderBy(glyph => glyph.PixelX).Select(glyph => glyph.Character)]));
        Assert.AreEqual(time, new string([.. glyphs.Where(glyph => glyph.PixelY == 3 * 16 && glyph.PixelX >= 73 * 8 && glyph.PixelX <= 77 * 8)
            .OrderBy(glyph => glyph.PixelX).Select(glyph => glyph.Character)]));
        Assert.IsTrue(glyphs.Where(glyph => glyph.PixelY == 2 * 16 && glyph.PixelX > 72 * 8 && glyph.PixelX < 78 * 8)
            .All(glyph => glyph.ForeColor == Colors.Normal));
        Assert.IsTrue(glyphs.Where(glyph => glyph.PixelY == 3 * 16 && glyph.PixelX > 72 * 8 && glyph.PixelX < 78 * 8)
            .All(glyph => glyph.ForeColor == Colors.Dark));
    }

    [TestMethod]
    [DataRow(54.99, "normal")]
    [DataRow(55.0, "light")]
    [DataRow(55.25, "normal")]
    [DataRow(55.5, "dark")]
    [DataRow(55.7, "normal")]
    [DataRow(55.85, "light")]
    public void Timer_WarningBorderUsesSelectionGlowOnlyInLastTenSeconds(double elapsed, string expectedColor)
    {
        var timer = new WorldTimer(65);
        timer.Advance(elapsed);
        var glyphs = new List<Glyph>();
        var backdrop = new LightingFrame();
        new WorldTimerRenderer().AddTimer(glyphs, backdrop, timer, 80, Colors, 25, 8, 16);

        var border = glyphs.Where(glyph => glyph.PixelY == 16 || glyph.PixelY == 4 * 16
            || glyph.PixelX == 72 * 8 || glyph.PixelX == 78 * 8).ToArray();
        Assert.IsNotEmpty(border);
        Assert.IsTrue(border.All(glyph => glyph.ForeColor == expectedColor));
        Assert.AreEqual(new LightingRectangle(72 * 8, 16, 7 * 8, 4 * 16, 25), Assert.ContainsSingle(backdrop.Rectangles));
    }

    [TestMethod]
    public void Timer_ShortStartingTimeBeginsWithBrightWarning()
    {
        var glyphs = new List<Glyph>();
        new WorldTimerRenderer().AddTimer(glyphs, new LightingFrame(), new WorldTimer(5), 80, Colors, 25, 8, 16);
        Assert.AreEqual(Colors.Light, Assert.ContainsSingle(glyphs.Where(glyph => glyph.PixelX == 72 * 8 && glyph.PixelY == 16)).ForeColor);
    }
}

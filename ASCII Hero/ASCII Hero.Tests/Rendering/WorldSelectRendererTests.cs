using System.Reflection;
using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.Browser;
using ASCII_Hero.Client.Game.Menu;
using ASCII_Hero.Client.Game.Rendering;

namespace ASCII_Hero.Tests.Rendering;

[TestClass]
public sealed class WorldSelectRendererTests
{
    [TestMethod]
    [DataRow("0.5.0+123456789abcdef", "v0.5.0 build 1234567")]
    [DataRow("0.5.0+abc", "v0.5.0 build abc")]
    [DataRow("0.5.0", "v0.5.0")]
    public void FormatVersionLabel_UsesVersionAndAvailableShortRevision(string version, string expected)
    {
        Assert.AreEqual(expected, WorldSelectRenderer.FormatVersionLabel(version));
    }

    [TestMethod]
    public async Task BuildFrame_DrawsVersionInDarkTintAtBottomRightAfterIntro()
    {
        var colors = await InterfaceColors.LoadAsync(new TestColorsProvider());
        var screen = new WorldSelectScreen([], visibleSlotCount: 0);
        screen.Update(new InputState(), WorldSelectScreen.IntroDurationSeconds);

        var glyphs = WorldSelectRenderer.BuildFrame(screen, colors, viewportWidthCells: 100, viewportHeightCells: 40,
            cellWidthPixels: 8, cellHeightPixels: 16);
        var version = WorldSelectRenderer.VersionLabel;
        var versionGlyphs = glyphs.Where(glyph => glyph.PixelY == 39 * 16).OrderBy(glyph => glyph.PixelX).ToArray();

        Assert.AreEqual(version, string.Concat(versionGlyphs.Select(glyph => glyph.Character)));
        Assert.HasCount(version.Length, versionGlyphs);
        for (var index = 0; index < version.Length; index++)
        {
            Assert.AreEqual((100 - version.Length + index) * 8.0, versionGlyphs[index].PixelX);
            Assert.AreEqual("#123456", versionGlyphs[index].ForeColor);
            Assert.IsNull(versionGlyphs[index].BackColor);
        }
        var assemblyVersion = typeof(WorldSelectRenderer).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion;
        Assert.AreEqual(WorldSelectRenderer.FormatVersionLabel(assemblyVersion), version);
    }

    [TestMethod]
    public void BuildFrame_DoesNotDrawVersionDuringIntro()
    {
        var screen = new WorldSelectScreen([], visibleSlotCount: 0);
        var glyphs = WorldSelectRenderer.BuildFrame(screen, InterfaceColors.Fallback,
            viewportWidthCells: 100, viewportHeightCells: 40, cellWidthPixels: 8, cellHeightPixels: 16);

        Assert.IsFalse(glyphs.Any(glyph => glyph.PixelY == 39 * 16));
    }

    private sealed class TestColorsProvider : IAssetFileProvider
    {
        public Task<string?> TryReadTextAsync(string relativePath) => Task.FromResult<string?>(
            "[Defaults]\nForeground = Green\n[Green]\nGreenDark = #123456\nGreenNormal = #abcdef\nGreenLight = #ffffff");
    }
}

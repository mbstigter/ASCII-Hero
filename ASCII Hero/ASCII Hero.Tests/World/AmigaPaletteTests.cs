using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.Rendering;
using ASCII_Hero.Client.Game.World;

namespace ASCII_Hero.Tests.World;

[TestClass]
public sealed class AmigaPaletteTests
{
    [TestMethod]
    public async Task Amiga_UsesLocalVividPaletteWithoutRecoloringGlobalPalette()
    {
        var provider = new DiskAssetFileProvider();
        var world = await World2D.LoadAsync(provider, "Amiga");
        var global = await ColorPalette.LoadAsync(provider, null);
        var expected = new Dictionary<char, (string Local, string Global)>
        {
            ['L'] = ("#FF2222", "#992200"),
            ['K'] = ("#A00C18", "#4A080A"),
            ['3'] = ("#FFFFFF", "#FFFFFF"),
            ['2'] = ("#D0D0D0", "#9AA0A6"),
            ['H'] = ("#244C9C", "#17437A"),
            ['G'] = ("#102858", "#0A1B36")
        };
        foreach (var (code, colors) in expected)
        {
            Assert.AreEqual(colors.Local, world.Palette.TryGetColor(code));
            Assert.AreEqual(colors.Global, global.TryGetColor(code));
        }
        var glyphs = new WorldRenderer().BuildFrame(world, new Camera(), 80, 25);
        foreach (var color in new[] { "#FF2222", "#A00C18", "#D0D0D0", "#FFFFFF", "#102858" })
        {
            Assert.IsTrue(glyphs.Any(glyph => glyph.ForeColor == color || glyph.BackColor == color), color);
        }
    }

    [TestMethod]
    public async Task Amiga_IsSingleCatalogEntryWithLocalThumbnailColors()
    {
        var provider = new DiskAssetFileProvider();
        var names = await WorldCatalog.LoadWorldNamesAsync(provider);
        Assert.AreEqual(1, names.Count(name => name == "Amiga"));
        Assert.DoesNotContain("AmigaV2", names);
        var summary = await WorldCatalog.LoadAsync(provider, "Amiga");
        Assert.AreEqual("Amiga", summary.Title);
        Assert.AreEqual('H', summary.WorldBackdrop);
        Assert.AreEqual("#244C9C", summary.Palette.TryGetColor('H'));
        Assert.AreEqual("#FF2222", summary.Palette.TryGetColor('L'));
        Assert.AreEqual("#FFFFFF", summary.Palette.TryGetColor('3'));
        var frame = Assert.ContainsSingle(summary.ThumbnailFrames);
        summary.AdvanceThumbnailAnimation(10);
        Assert.AreSame(frame, summary.CurrentThumbnailFrame);
    }
}

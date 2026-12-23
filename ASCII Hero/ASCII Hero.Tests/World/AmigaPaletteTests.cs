using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.World;

namespace ASCII_Hero.Tests.World;

[TestClass]
public sealed class AmigaPaletteTests
{
    [TestMethod]
    public async Task Amiga_IsHiddenCatalogEntryWithLocalThumbnailColors()
    {
        var provider = new DiskAssetFileProvider();
        var names = await WorldCatalog.LoadWorldNamesAsync(provider);
        Assert.DoesNotContain("_EasterEggs/Amiga", names);
        Assert.DoesNotContain("AmigaV2", names);
        var summary = await WorldCatalog.LoadAsync(provider, "_EasterEggs/Amiga");
        Assert.AreEqual("Amiga", summary.Title);
        Assert.AreEqual("#244C9C", summary.Palette.TryGetColor('H'));
        Assert.AreEqual("#FF2222", summary.Palette.TryGetColor('L'));
        Assert.AreEqual("#FFFFFF", summary.Palette.TryGetColor('3'));
        var frame = Assert.ContainsSingle(summary.ThumbnailFrames);
        summary.AdvanceThumbnailAnimation(10);
        Assert.AreSame(frame, summary.CurrentThumbnailFrame);
    }
}

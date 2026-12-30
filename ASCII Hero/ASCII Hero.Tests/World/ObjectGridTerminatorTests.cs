using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.World;

namespace ASCII_Hero.Tests.World;

[TestClass]
public sealed class ObjectGridTerminatorTests
{
    private sealed class ObjectGridProvider(string suffix, Func<string, string> transform) : IAssetFileProvider
    {
        private readonly DiskAssetFileProvider _disk = new();

        public async Task<string?> TryReadTextAsync(string path)
        {
            var content = await _disk.TryReadTextAsync(path);
            return content is not null && path.EndsWith(suffix, StringComparison.Ordinal)
                ? transform(content)
                : content;
        }
    }

    private static string WithoutTerminator(string content)
    {
        var normalized = content.Replace("\r\n", "\n").TrimEnd('\n');
        return normalized.EndsWith("\n//end", StringComparison.Ordinal)
            ? normalized[..^"\n//end".Length]
            : normalized;
    }

    [TestMethod]
    [DataRow("AncientWorld", 0, "AncientWorld_objects.txt")]
    [DataRow("AncientWorld", 1, "AncientWorld_1_objects.txt")]
    public async Task FinalMarker_PreservesWorldDimensionsAndPlacements(string name, int subWorld, string suffix)
    {
        var plain = await World2D.LoadAsync(new ObjectGridProvider(suffix, WithoutTerminator), name, subWorld: subWorld);
        var terminated = await World2D.LoadAsync(new ObjectGridProvider(suffix,
            content => WithoutTerminator(content) + "\r\n//end\r\n"), name, subWorld: subWorld);

        Assert.AreEqual(plain.WidthCells, terminated.WidthCells);
        Assert.AreEqual(plain.HeightCells, terminated.HeightCells);
        Assert.AreEqual(plain.Player.Position, terminated.Player.Position);
        CollectionAssert.AreEqual(
            plain.Objects.Select(body => (body.GetType(), body.Position)).ToArray(),
            terminated.Objects.Select(body => (body.GetType(), body.Position)).ToArray());
    }

    [TestMethod]
    public void ShippedObjectGrids_EndWithMarkerWithoutChangingCells()
    {
        var root = Path.Combine(DiskAssetFileProvider.WwwRoot, "Assets", "Worlds");
        var files = Directory.GetFiles(root, "*_objects.txt", SearchOption.AllDirectories);
        Assert.IsNotEmpty(files);
        foreach (var file in files)
        {
            var content = File.ReadAllText(file).Replace("\r\n", "\n");
            Assert.IsTrue(content.EndsWith("\n//end", StringComparison.Ordinal)
                || content.EndsWith("\n//end\n", StringComparison.Ordinal), file);
            var marked = Assert.ContainsSingle(AssetTextReader.ParseCharsLayer(content, '.'));
            var unmarked = Assert.ContainsSingle(AssetTextReader.ParseCharsLayer(WithoutTerminator(content), '.'));
            Assert.AreEqual(unmarked.GetLength(0), marked.GetLength(0), file);
            Assert.AreEqual(unmarked.GetLength(1), marked.GetLength(1), file);
            CollectionAssert.AreEqual(unmarked.Cast<char>().ToArray(), marked.Cast<char>().ToArray(), file);
        }
    }

    [TestMethod]
    public void StaticWorldArt_EndMarkersPreserveFixedSizeLayers()
    {
        var root = Path.Combine(DiskAssetFileProvider.WwwRoot, "Assets", "Worlds");
        var files = Directory.GetFiles(root, "*.txt", SearchOption.AllDirectories)
            .Where(file => new[] { "_background_", "_foreground_" }.Any(part => Path.GetFileName(file).Contains(part, StringComparison.Ordinal)))
            .ToArray();
        Assert.IsNotEmpty(files);
        foreach (var file in files)
        {
            var content = File.ReadAllText(file).Replace("\r\n", "\n");
            Assert.IsTrue(content.EndsWith("\n//end", StringComparison.Ordinal)
                || content.EndsWith("\n//end\n", StringComparison.Ordinal), file);
            var plain = WithoutTerminator(content);
            var parsed = Assert.ContainsSingle(AssetTextReader.ParseCharsLayer(plain, '.'));
            var width = parsed.GetLength(1);
            var height = parsed.GetLength(0);
            var marked = Assert.ContainsSingle(AssetTextReader.ParseFixedSizeFrames(content, width, height, '.'));
            var unmarked = Assert.ContainsSingle(AssetTextReader.ParseFixedSizeFrames(plain, width, height, '.'));
            CollectionAssert.AreEqual(unmarked.Cast<char>().ToArray(), marked.Cast<char>().ToArray(), file);
        }
    }

    [TestMethod]
    public async Task MultipleObjectGrids_AreRejected()
    {
        var provider = new ObjectGridProvider("AncientWorld_objects.txt",
            content => WithoutTerminator(content) + "\n//end frame\n.\n//end\n");
        var error = await Assert.ThrowsExactlyAsync<FormatException>(() => World2D.LoadAsync(provider, "AncientWorld"));
        Assert.Contains("exactly one grid", error.Message);
    }
}

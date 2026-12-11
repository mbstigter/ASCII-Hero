using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.Rendering;
using ASCII_Hero.Client.Game.World;

namespace ASCII_Hero.Tests.World;

[TestClass]
public sealed class CeilingLightTests
{
    [TestMethod]
    public async Task Throwables_CeilingLightRepeatsBarAndEmitsAcrossBothEnds()
    {
        var world = await World2D.LoadAsync(new PlacedCeilingLightProvider(), "Throwables");
        Assert.IsEmpty(world.Objects.Where(body => body.Sprite.Name is "Column" or "ColumnCapital" or "ColumnBase"));
        var light = world.Objects.Single(body => body.Sprite.Name == "Light/CeilingLight");
        Assert.AreEqual(new Vector2D(30, 5), light.Position);
        Assert.AreEqual(18, light.Frame.Width);
        Assert.AreEqual('▐', light.Frame.Chars[0, 0]);
        Assert.AreEqual('▌', light.Frame.Chars[0, 17]);
        for (var x = 1; x < 17; x++)
        {
            Assert.AreEqual('▄', light.Frame.Chars[0, x]);
            Assert.AreEqual('3', light.Frame.Fore[0, x]);
        }
        Assert.AreEqual(new LightColor(176, 194, 222), light.LightColor);
        Assert.IsNotNull(light.Frame.Light);
        Assert.AreEqual(28, light.Frame.Light.GetLength(1));
        world.Objects.Clear();
        world.Objects.Add(light);
        var lights = LightingRenderer.BuildFrame(world, new Camera(), 100, 25, 16, 32).Lights;
        var cells = lights.ToDictionary(rect => (rect.X / 16, rect.Y / 32));
        Assert.AreEqual(-10, cells[(25, 6)].Lighting);
        Assert.AreEqual(-100, cells[(35, 6)].Lighting);
        Assert.AreEqual(-10, cells[(52, 6)].Lighting);
        Assert.AreEqual(-70, cells[(35, 7)].Lighting);
        Assert.AreEqual(-10, cells[(35, 12)].Lighting);
        Assert.AreEqual(light.LightColor, cells[(25, 6)].Color);
    }

    [TestMethod]
    public async Task PlacementsSharingAsset_ValidateOnlyTheirOwnClipSpans()
    {
        var world = await World2D.LoadAsync(new PlacedCeilingLightProvider(addWideLight: true), "Throwables");
        var lights = world.Objects.Where(body => body.Sprite.Name == "Light/CeilingLight").ToArray();
        Assert.HasCount(2, lights);
        Assert.AreEqual(18, lights.Single(body => body.Clip.Name == "default").Frame.Width);
        Assert.AreEqual(25, lights.Single(body => body.Clip.Name == "wide").Frame.Width);
    }

    // Places the shipped CeilingLight placement at its usual spot, so these tests don't depend on
    // whether the world currently has it in its object grid.
    private sealed class PlacedCeilingLightProvider(bool addWideLight = false) : IAssetFileProvider
    {
        private readonly DiskAssetFileProvider _disk = new();

        public async Task<string?> TryReadTextAsync(string relativePath)
        {
            if (addWideLight && relativePath.EndsWith("CeilingLight_wide_characters.txt", StringComparison.Ordinal))
                return new string('x', 22);
            var text = await _disk.TryReadTextAsync(relativePath);
            if (text is null) return null;
            if (addWideLight && relativePath.EndsWith("CeilingLight_settings.ini", StringComparison.Ordinal))
                return text + "\n[Layout.wide]\nStartLength = 20\n";
            if (addWideLight && relativePath.EndsWith("Throwables_objects.ini", StringComparison.Ordinal))
                return text.Replace("C = CeilingLight", "C = CeilingLight\nZ = WideCeilingLight", StringComparison.Ordinal)
                    + "\n[WideCeilingLight]\nAsset = Light/CeilingLight\nClip = wide\nKind = StaticObject\nSpan = 25\n";
            if (relativePath.EndsWith("Throwables_objects.txt", StringComparison.Ordinal))
            {
                text = PlaceCeilingLight(text);
                return addWideLight ? "Z" + text[1..] : text;
            }
            return text;
        }

        private static string PlaceCeilingLight(string objects)
        {
            var lines = objects.Split('\n');
            var row = lines[5].ToCharArray();
            row[30] = 'C';
            lines[5] = new string(row);
            return string.Join('\n', lines);
        }
    }
}

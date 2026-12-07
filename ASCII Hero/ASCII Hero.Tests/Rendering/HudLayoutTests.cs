using System.Reflection;
using ASCII_Hero.Client.Game;
using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.Rendering;
using ASCII_Hero.Client.Game.World;

namespace ASCII_Hero.Tests.Rendering;

[TestClass]
public sealed class HudLayoutTests
{
    [TestMethod]
    [DataRow(5, "  5")]
    [DataRow(123, "123")]
    [DataRow(1234, "1234")]
    public async Task AddHud_ScoreUsesThreeCellMinimumAndGearBoxFollowsNarrowerPanel(int score, string expectedScore)
    {
        var loop = new GameLoop(null!, null!, null!);
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "PhysicsTest1");
        world.Player.Lives = 3;
        world.Player.Rings = 12;
        world.Player.Score = score;
        world.Player.Gear.Clear();
        world.Player.Gear.Add(new Gear2D("Key", 'k'));
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        typeof(GameLoop).GetField("_world", flags)!.SetValue(loop, world);
        typeof(GameLoop).GetMethod("ApplyInterfaceColors", flags)!.Invoke(loop, [InterfaceColors.Fallback]);

        var glyphs = new List<Glyph>();
        var backdrop = new LightingFrame();
        typeof(GameLoop).GetMethod("AddHud", flags)!.Invoke(loop, [glyphs, backdrop]);

        var hud = (UIFrame)typeof(GameLoop).GetField("_hudBox", flags)!.GetValue(loop)!;
        var gear = (UIFrame)typeof(GameLoop).GetField("_hudGearBox", flags)!.GetValue(loop)!;
        var gearLabel = (UILabel)typeof(GameLoop).GetField("_hudGearLabel", flags)!.GetValue(loop)!;
        var label = (UILabel)typeof(GameLoop).GetField("_hudText", flags)!.GetValue(loop)!;
        var text = glyphs.Where(glyph => glyph.PixelY == 2 * 32 && glyph.PixelX >= 3 * 16 && glyph.PixelX < (3 + label.Width) * 16)
            .TakeLast(label.Width).Select(glyph => glyph.Character);

        Assert.AreEqual(35.0, hud.Width);
        Assert.AreEqual(37.0, gear.Col);
        Assert.AreEqual(38.0, gearLabel.Col);
        Assert.AreEqual($"Lives:  3  Rings: 12  Score:{expectedScore}", new string([.. text]));
        CollectionAssert.AreEqual(new[]
        {
            new LightingRectangle(16, 32, 560, 128, 25),
            new LightingRectangle(592, 32, 112, 128, 25)
        }, backdrop.Rectangles.ToArray());
        Assert.IsTrue(glyphs.All(glyph => glyph.BackColor is null));
    }
}

using System.Reflection;
using ASCII_Hero.Client.Game;
using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.Physics;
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

    [TestMethod]
    public async Task ExtraLife_LivesCounterFollowsEffectTintAndRestoresInterfaceColor()
    {
        var loop = new GameLoop(null!, null!, null!);
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "Parallax");
        var player = world.Player;
        player.Lives = 1000;
        player.Rings = 4;
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        typeof(GameLoop).GetField("_world", flags)!.SetValue(loop, world);
        typeof(GameLoop).GetMethod("ApplyInterfaceColors", flags)!.Invoke(loop, [InterfaceColors.Fallback]);

        Glyph[] HudRow()
        {
            var glyphs = new List<Glyph>();
            typeof(GameLoop).GetMethod("AddHud", flags)!.Invoke(loop, [glyphs, new LightingFrame()]);
            return glyphs.Where(glyph => glyph.PixelY == 2 * 32 && glyph.PixelX >= 3 * 16 && glyph.PixelX < 35 * 16)
                .OrderBy(glyph => glyph.PixelX).ToArray();
        }

        var initial = HudRow();
        var initialText = new string(initial.Select(glyph => glyph.Character).ToArray());
        Assert.AreEqual("Lives:1000  Rings:  4  Score:  0", initialText);
        var ring = world.Objects.OfType<Collectable2D>().First(item => item.Type == CollectableType.Ring);
        InteractionHandler.OnCollected(world, player, ring);
        var effect = world.Objects.OfType<EffectInstance2D>().Single(item => item.Clip.Name == "extralife");
        var animation = new AnimationSystem();

        foreach (var (delta, color) in new[] { (0.0, 'N'), (0.11, 'M'), (0.1, 'L'), (0.1, 'N') })
        {
            animation.Update(world, delta);
            var row = HudRow();
            Assert.AreEqual("Lives:1001  Rings:  0  Score:  5", new string(row.Select(glyph => glyph.Character).ToArray()));
            Assert.IsTrue(row.Skip(6).Take(4).All(glyph => glyph.ForeColor == world.Palette.TryGetColor(color)));
            CollectionAssert.AreEqual(initial.Take(6).Concat(initial.Skip(10)).Select(glyph => glyph.ForeColor).ToArray(),
                row.Take(6).Concat(row.Skip(10)).Select(glyph => glyph.ForeColor).ToArray());
        }

        effect.Tick(2);
        var restored = HudRow();
        Assert.IsTrue(restored.Skip(6).Take(4).All(glyph => glyph.ForeColor == InterfaceColors.Fallback.Interface.Dark));
    }

    [TestMethod]
    public async Task ExtraLife_HudIgnoresOtherEffectsAndUsesNewestActiveReward()
    {
        var loop = new GameLoop(null!, null!, null!);
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "Parallax");
        var player = world.Player;
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        typeof(GameLoop).GetField("_world", flags)!.SetValue(loop, world);
        typeof(GameLoop).GetMethod("ApplyInterfaceColors", flags)!.Invoke(loop, [InterfaceColors.Fallback]);

        string LivesColor()
        {
            var glyphs = new List<Glyph>();
            typeof(GameLoop).GetMethod("AddHud", flags)!.Invoke(loop, [glyphs, new LightingFrame()]);
            return glyphs.Single(glyph => glyph.PixelX == 11 * 16 && glyph.PixelY == 2 * 32).ForeColor;
        }

        var unrelated = new EffectInstance2D();
        unrelated.Spawn(player.Sprite, "extralife", player.Position, followTarget: player);
        world.Objects.Add(unrelated);
        Assert.AreEqual(InterfaceColors.Fallback.Interface.Dark, LivesColor());

        var rings = world.Objects.OfType<Collectable2D>().Where(item => item.Type == CollectableType.Ring).Take(2).ToArray();
        player.Rings = 4;
        InteractionHandler.OnCollected(world, player, rings[0]);
        var older = world.Objects.OfType<EffectInstance2D>().Last(effect => effect.Clip.Name == "extralife");
        older.Tick(0.11);
        player.Rings = 4;
        InteractionHandler.OnCollected(world, player, rings[1]);
        var newer = world.Objects.OfType<EffectInstance2D>().Last(effect => effect.Clip.Name == "extralife");
        Assert.AreEqual(world.Palette.TryGetColor('N'), LivesColor());
        newer.Tick(2);
        Assert.AreEqual(world.Palette.TryGetColor('M'), LivesColor());
        older.Tick(2);
        Assert.AreEqual(InterfaceColors.Fallback.Interface.Dark, LivesColor());
    }
}

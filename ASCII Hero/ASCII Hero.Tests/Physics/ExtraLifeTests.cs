using ASCII_Hero.Client.Game.Physics;
using ASCII_Hero.Client.Game.Rendering;
using ASCII_Hero.Client.Game.World;

namespace ASCII_Hero.Tests.Physics;

[TestClass]
public sealed class ExtraLifeTests
{
    [TestMethod]
    public async Task Parallax_EveryFiveRingsAwardsLifeAndCelebrates()
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "Parallax");
        var player = world.Player;
        var rings = world.Objects.OfType<Collectable2D>().Where(item => item.Type == CollectableType.Ring).Take(10).ToArray();
        Assert.AreEqual(5, world.RingsPerLife);
        Assert.HasCount(10, rings);
        Assert.AreEqual("extralife", player.ExtraLifeEffectClipName);
        Assert.AreEqual("ExtraLife", player.ExtraLifeSoundName);
        Assert.IsTrue(world.Sounds.Definitions.Any(sound => sound.Name == "ExtraLife"));
        var initialLives = player.Lives;
        var initialHealth = player.Health;
        world.DrainPendingSounds();

        for (var index = 0; index < rings.Length; index++)
        {
            InteractionHandler.OnCollected(world, player, rings[index]);
            var award = (index + 1) % 5 == 0;
            Assert.AreEqual((index + 1) % 5, player.Rings);
            Assert.AreEqual(initialLives + (index + 1) / 5, player.Lives);
            Assert.AreEqual((index + 1) * 5, player.Score);
            Assert.AreEqual(initialHealth, player.Health);
            CollectionAssert.AreEqual(award ? new[] { "RingPickup", "ExtraLife" } : new[] { "RingPickup" }, world.DrainPendingSounds().ToArray());
            Assert.AreEqual((index + 1) / 5, world.Objects.OfType<EffectInstance2D>().Count(effect => effect.Clip.Name == "extralife"));
        }

        var celebration = world.Objects.OfType<EffectInstance2D>().First(effect => effect.Clip.Name == "extralife");
        Assert.AreSame(player, celebration.FollowTarget);
        Assert.AreEqual(new Vector2D(player.Position.X - 2, player.Position.Y - 3), celebration.Position);
        Assert.AreEqual(2, celebration.Frame.Height);
        Assert.AreEqual(6, celebration.Frame.Width);
        Assert.AreEqual(" ▄  ▄█", new string(Enumerable.Range(0, celebration.Frame.Width).Select(x => celebration.Frame.Chars[0, x]).ToArray()));
        Assert.AreEqual("▀█▀  █", new string(Enumerable.Range(0, celebration.Frame.Width).Select(x => celebration.Frame.Chars[1, x]).ToArray()));
        Assert.AreEqual('N', celebration.CurrentTintColor);
        celebration.Tick(0.11);
        Assert.AreEqual('M', celebration.CurrentTintColor);
        player.Position = new Vector2D(30, 10);
        celebration.Follow();
        Assert.AreEqual(new Vector2D(28, 7), celebration.Position);
        celebration.Tick(1.1);
        Assert.IsTrue(celebration.IsExpiredAndShouldBeRemoved);
    }

    [TestMethod]
    public async Task Celebration_ArtworkAndPlayerCycleThroughMatchingColors()
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "Parallax");
        var player = world.Player;
        player.Position = new Vector2D(30, 10);
        player.Rings = 4;
        var ring = world.Objects.OfType<Collectable2D>().First(item => item.Type == CollectableType.Ring);
        InteractionHandler.OnCollected(world, player, ring);
        var celebration = world.Objects.OfType<EffectInstance2D>().Single(effect => effect.Clip.Name == "extralife");
        var animation = new AnimationSystem();
        var renderer = new WorldRenderer { CellWidthPixels = 1, CellHeightPixels = 1 };
        var camera = new Camera();

        foreach (var (delta, color) in new[] { (0.0, 'N'), (0.11, 'M'), (0.1, 'L'), (0.1, 'N') })
        {
            animation.Update(world, delta);
            Assert.AreEqual(color, player.TintColor);
            for (var y = 0; y < celebration.Frame.Height; y++)
            {
                for (var x = 0; x < celebration.Frame.Width; x++)
                {
                    if (celebration.Frame.Chars[y, x] != ' ')
                    {
                        Assert.AreEqual(color, celebration.Frame.Fore[y, x]);
                    }
                }
            }
            var glyphs = renderer.BuildFrame(world, camera, viewportWidthCells: 80, viewportHeightCells: 25);
            Assert.IsTrue(glyphs.Any(glyph => glyph.PixelX == 29 && glyph.PixelY == 7
                && glyph.Character == '▄' && glyph.ForeColor == world.Palette.TryGetColor(color)));
        }
    }

    [TestMethod]
    public async Task Mountains_UsesDefaultThresholdAndRewardFeedback()
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "TheMountains");
        var ring = world.Objects.OfType<Collectable2D>().First(item => item.Type == CollectableType.Ring);
        Assert.AreEqual(25, world.RingsPerLife);
        world.Player.Rings = 24;
        world.DrainPendingSounds();

        InteractionHandler.OnCollected(world, world.Player, ring);
        InteractionHandler.OnCollected(world, world.Player, ring);

        Assert.AreEqual(0, world.Player.Rings);
        Assert.AreEqual(world.StartingLives + 1, world.Player.Lives);
        CollectionAssert.AreEqual(new[] { "RingPickup", "ExtraLife" }, world.DrainPendingSounds().ToArray());
        Assert.HasCount(1, world.Objects.OfType<EffectInstance2D>().Where(effect => effect.Clip.Name == "extralife").ToArray());
    }

    [TestMethod]
    public async Task RewardWithoutOptionalFeedback_StillAwardsLife()
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "Parallax");
        var ring = world.Objects.OfType<Collectable2D>().First(item => item.Type == CollectableType.Ring);
        world.Player.ExtraLifeEffectClipName = null;
        world.Player.ExtraLifeSoundName = null;
        world.Player.Rings = 4;
        world.DrainPendingSounds();

        InteractionHandler.OnCollected(world, world.Player, ring);

        Assert.AreEqual(0, world.Player.Rings);
        Assert.AreEqual(world.StartingLives + 1, world.Player.Lives);
        CollectionAssert.AreEqual(new[] { "RingPickup" }, world.DrainPendingSounds().ToArray());
        Assert.IsFalse(world.Objects.OfType<EffectInstance2D>().Any(effect => effect.FollowTarget == world.Player));
    }
}

using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.Browser;
using ASCII_Hero.Client.Game.Physics;
using ASCII_Hero.Client.Game.Rendering;
using ASCII_Hero.Client.Game.World;

namespace ASCII_Hero.Tests.World;

[TestClass]
public sealed class BreakoutWorldTests
{
    private static async Task<(World2D World, DynamicObject2D Ball, StaticHazard2D Brick)> LoadAsync()
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "Breakout");
        var ball = world.Objects.OfType<DynamicObject2D>().Single(body => body.Sprite.Name == "Rock");
        return (world, ball, world.Objects.OfType<StaticHazard2D>().Last());
    }

    [TestMethod]
    public async Task WorldHasSixFullRowsAndWalkOnlyPaddle()
    {
        var (world, ball, _) = await LoadAsync();
        Assert.Contains("Breakout", await WorldCatalog.LoadWorldNamesAsync(new DiskAssetFileProvider()));
        Assert.AreEqual(80, world.WidthCells);
        Assert.AreEqual(25, world.HeightCells);
        Assert.AreEqual(new Vector2D(5, 1), world.Player.Size);
        Assert.AreEqual("▀▀▀▀▀", new string([.. Enumerable.Range(0, 5).Select(x => world.Player.Frame.Chars[0, x])]));
        Assert.AreEqual('●', ball.Frame.Chars[0, 0]);
        Assert.IsTrue(world.Player.AllowsMovement("Walk"));
        Assert.IsFalse(world.Player.AllowsMovement("Jump"));
        Assert.IsFalse(world.Player.AllowsMovement("Crawl"));
        Assert.IsFalse(ball.GravityAffected);
        Assert.AreEqual(1.0, ball.ImpactDamage);
        Assert.AreEqual(0.0, world.Materials.Get("Air").Viscosity);
        var rows = world.Objects.OfType<StaticHazard2D>().GroupBy(brick => brick.Position.Y).OrderBy(row => row.Key).ToArray();
        Assert.HasCount(6, rows);
        foreach (var row in rows)
        {
            Assert.HasCount(16, row);
            CollectionAssert.AreEqual(Enumerable.Range(0, 16).Select(i => (double)(i * 5)).ToArray(), row.Select(brick => brick.Position.X).Order().ToArray());
            Assert.IsTrue(row.All(brick => brick.IsKillable && !brick.IsPassable && brick.Damage == 0));
        }
        Assert.HasCount(6, rows.Select(row => row.First().ForeColorOverride).Distinct());
    }

    [TestMethod]
    public async Task BricksAndThumbnailUseOneHalfCellGapWithBackdropShowingThrough()
    {
        var (world, _, _) = await LoadAsync();
        var bricks = world.Objects.OfType<StaticHazard2D>().ToArray();
        foreach (var brick in bricks)
        {
            Assert.AreEqual("████▌", new string([.. Enumerable.Range(0, 5).Select(x => brick.Frame.Chars[0, x])]));
        }

        var glyphs = new WorldRenderer().BuildFrame(world, new Camera(), 80, 25);
        var halfBlocks = glyphs.Where(glyph => glyph.Character == '▌').ToArray();
        Assert.HasCount(96, halfBlocks);
        Assert.IsTrue(halfBlocks.All(glyph => glyph.BackColor is null));

        var summary = await WorldCatalog.LoadAsync(new DiskAssetFileProvider(), "Breakout");
        var thumbnail = Assert.ContainsSingle(summary.ThumbnailFrames);
        Assert.AreEqual("#101010", summary.Palette.TryGetColor(summary.WorldBackdrop!.Value));
        for (var y = 0; y < 4; y++)
        {
            Assert.AreEqual("███▌███▌███▌███▌", new string([.. Enumerable.Range(0, 16).Select(x => thumbnail.Chars[y, x])]));
            Assert.IsTrue(Enumerable.Range(0, 16).All(x => thumbnail.Back[y, x] == summary.EmptyChar));
        }
    }

    [TestMethod]
    public async Task BallStrikesBrickFromBelow_BouncesAndRemovesIt()
    {
        var (world, ball, brick) = await LoadAsync();
        ball.Position = new Vector2D(brick.Position.X + 2, brick.Position.Y + 0.9);
        ball.Velocity = new Vector2D(0, -8);
        new CollisionSystem().Resolve(world, 1.0 / 120);
        world.ApplyPendingRemovals();
        Assert.DoesNotContain(brick, world.Objects);
        Assert.AreEqual(8, ball.Velocity.Y, 0.0001);
    }

    [TestMethod]
    public async Task ImpactDamageIsOptInAndHonorsThreshold()
    {
        var (world, ball, brick) = await LoadAsync();
        var collision = new CollisionSystem();
        ball.ImpactDamage = null;
        ball.Position = new Vector2D(brick.Position.X + 2, brick.Position.Y + 0.9);
        ball.Velocity = new Vector2D(0, -8);
        collision.Resolve(world, 1.0 / 120);
        world.ApplyPendingRemovals();
        Assert.Contains(brick, world.Objects);
        Assert.AreEqual(1, brick.Health);

        collision.Reset();
        ball.ImpactDamage = 1;
        ball.ImpactHitSpeed = 9;
        ball.Position = new Vector2D(brick.Position.X + 2, brick.Position.Y + 0.9);
        ball.Velocity = new Vector2D(0, -8);
        collision.Resolve(world, 1.0 / 120);
        world.ApplyPendingRemovals();
        Assert.Contains(brick, world.Objects);
        Assert.AreEqual(1, brick.Health);
    }

    [TestMethod]
    public async Task PaddleWalksOnFloorAndIgnoresJumpAndCrawl()
    {
        var (world, _, _) = await LoadAsync();
        var physics = new PhysicsSystem();
        var collision = new CollisionSystem();
        var input = new InputState();
        const double dt = 1.0 / 120;
        for (var i = 0; i < 30; i++)
        {
            physics.Step(world, input, dt);
            collision.Resolve(world, dt);
            world.ApplyPendingRemovals();
        }
        Assert.IsTrue(world.Player.IsGrounded);
        var start = world.Player.Position;
        input.KeyDown("ArrowRight");
        input.KeyDown("ArrowDown");
        input.KeyDown("Space");
        for (var i = 0; i < 60; i++)
        {
            physics.Step(world, input, dt);
            collision.Resolve(world, dt);
            world.ApplyPendingRemovals();
        }
        Assert.IsGreaterThan(start.X + 1, world.Player.Position.X);
        Assert.AreEqual(start.Y, world.Player.Position.Y, 0.05);
        Assert.AreEqual("Walk", world.Player.Stance);
    }

    [TestMethod]
    public async Task BallContinuesMovingAndClearsBricksDuringSimulation()
    {
        var (world, ball, _) = await LoadAsync();
        var physics = new PhysicsSystem();
        var collision = new CollisionSystem();
        var input = new InputState();
        const double dt = 1.0 / 120;
        for (var i = 0; i < 7200; i++)
        {
            physics.Step(world, input, dt);
            collision.Resolve(world, dt);
            world.ApplyPendingRemovals();
            Assert.IsGreaterThan(2, Math.Sqrt(ball.Velocity.X * ball.Velocity.X + ball.Velocity.Y * ball.Velocity.Y));
        }
        Assert.IsLessThan(96, world.Objects.OfType<StaticHazard2D>().Count());
        Assert.IsGreaterThan(2, Math.Sqrt(ball.Velocity.X * ball.Velocity.X + ball.Velocity.Y * ball.Velocity.Y));
    }

    [TestMethod]
    public async Task PaddleReflectsBallWithoutLeavingFloor()
    {
        var (world, ball, _) = await LoadAsync();
        var paddle = world.Player;
        ball.Position = new Vector2D(paddle.Position.X + 2, paddle.Position.Y - ball.Size.Y + 0.1);
        ball.Velocity = new Vector2D(0, 8);
        new CollisionSystem().Resolve(world, 1.0 / 120);
        Assert.IsLessThan(-7.9, ball.Velocity.Y);
        Assert.AreEqual(23, paddle.Position.Y, 0.01);
    }

    [TestMethod]
    public async Task PassableHazardTakesOneHitPerContactAndCanBeHitAgainAfterSeparation()
    {
        var (world, ball, brick) = await LoadAsync();
        var collision = new CollisionSystem();
        brick.IsPassable = true;
        brick.Health = 3;
        brick.Recovery.DurationSeconds = 0;
        ball.Position = new Vector2D(brick.Position.X + 2, brick.Position.Y);
        ball.Velocity = new Vector2D(0, -8);
        collision.Resolve(world, 1.0 / 120);
        Assert.AreEqual(2, brick.Health);
        collision.Resolve(world, 1.0 / 120);
        Assert.AreEqual(2, brick.Health);
        ball.Position = new Vector2D(30, 18);
        collision.Resolve(world, 1.0 / 120);
        ball.Position = new Vector2D(brick.Position.X + 2, brick.Position.Y);
        collision.Resolve(world, 1.0 / 120);
        Assert.AreEqual(1, brick.Health);
    }

    private sealed class ModifiedSettingsProvider(string oldValue, string newValue) : IAssetFileProvider
    {
        private readonly DiskAssetFileProvider _disk = new();

        public async Task<string?> TryReadTextAsync(string relativePath)
        {
            var content = await _disk.TryReadTextAsync(relativePath);
            return relativePath.EndsWith("Breakout_objects.ini", StringComparison.Ordinal)
                ? content?.Replace(oldValue, newValue, StringComparison.Ordinal)
                : content;
        }
    }

    [TestMethod]
    [DataRow("ImpactDamage = 1", "ImpactDamage = -1")]
    [DataRow("ImpactDamage = 1", "ImpactDamage = NaN")]
    [DataRow("ImpactDamage = 1", "")]
    [DataRow("AllowedMovement = Walk", "AllowedMovement = Dance")]
    public async Task InvalidOptionalSettingsAreRejected(string original, string replacement)
    {
        await Assert.ThrowsExactlyAsync<FormatException>(() => World2D.LoadAsync(new ModifiedSettingsProvider(original, replacement), "Breakout"));
    }
}

using ASCII_Hero.Client.Game.Constants;
using ASCII_Hero.Client.Game.Physics;
using ASCII_Hero.Client.Game.World;

namespace ASCII_Hero.Tests.Physics;

[TestClass]
public sealed class DynamicImpactSoundTests
{
    private static readonly string[] ThrowableHit = ["ThrowableHit"];

    private static async Task<(World2D World, DynamicObject2D Ball)> LoadAsync()
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "_EasterEggs/Breakout");
        var ball = world.Objects.OfType<DynamicObject2D>().Single(body => body.Sprite.Name == "Rock");
        Assert.AreEqual("ThrowableHit", ball.HitSoundName);
        world.DrainPendingSounds();
        return (world, ball);
    }

    [TestMethod]
    [DataRow("floor")]
    [DataRow("paddle")]
    [DataRow("brick")]
    [DataRow("left")]
    [DataRow("right")]
    [DataRow("top")]
    [DataRow("bottom")]
    public async Task ConfiguredBall_PlaysSoundOnPhysicalImpact(string target)
    {
        var (world, ball) = await LoadAsync();
        switch (target)
        {
            case "floor":
                ball.Position = new Vector2D(10, 23.1);
                ball.Velocity = new Vector2D(0, 8);
                break;
            case "paddle":
                ball.Position = new Vector2D(world.Player.Position.X + 2, world.Player.Position.Y - 0.9);
                ball.Velocity = new Vector2D(0, 8);
                break;
            case "brick":
                var brick = world.Objects.OfType<StaticHazard2D>().Last();
                ball.Position = new Vector2D(brick.Position.X + 2, brick.Position.Y + 0.9);
                ball.Velocity = new Vector2D(0, -8);
                break;
            case "left":
                ball.Position = new Vector2D(-0.1, 18);
                ball.Velocity = new Vector2D(-8, 0);
                break;
            case "right":
                ball.Position = new Vector2D(79.1, 18);
                ball.Velocity = new Vector2D(8, 0);
                break;
            case "top":
                ball.Position = new Vector2D(10, -0.1);
                ball.Velocity = new Vector2D(0, -8);
                break;
            case "bottom":
                world.Objects.Remove(world.Objects.OfType<StaticObject2D>().First(body => body is not StaticHazard2D));
                ball.Position = new Vector2D(10, 24.1);
                ball.Velocity = new Vector2D(0, 8);
                break;
        }

        new CollisionSystem().Resolve(world, PhysicsConstants.FixedPhysicsStepSeconds);

        CollectionAssert.AreEqual(ThrowableHit, world.DrainPendingSounds().ToArray());
    }

    [TestMethod]
    [DataRow(0.5, true, false)]
    [DataRow(1.0, true, true)]
    [DataRow(8.0, false, false)]
    public async Task FloorImpact_RespectsSpeedThresholdAndOptionalSound(double speed, bool configured, bool audible)
    {
        var (world, ball) = await LoadAsync();
        if (!configured)
        {
            ball.HitSoundName = null;
        }
        ball.Position = new Vector2D(10, 23.1);
        ball.Velocity = new Vector2D(0, speed);

        new CollisionSystem().Resolve(world, PhysicsConstants.FixedPhysicsStepSeconds);

        CollectionAssert.AreEqual(audible ? ThrowableHit : [], world.DrainPendingSounds().ToArray());
    }

    [TestMethod]
    public async Task PassableHazardOverlap_CanDamageButDoesNotPlayImpactSound()
    {
        var (world, ball) = await LoadAsync();
        var brick = world.Objects.OfType<StaticHazard2D>().Last();
        brick.IsPassable = true;
        ball.Position = new Vector2D(brick.Position.X + 2, brick.Position.Y);
        ball.Velocity = new Vector2D(0, -8);

        new CollisionSystem().Resolve(world, PhysicsConstants.FixedPhysicsStepSeconds);

        Assert.AreEqual(0, brick.Health);
        Assert.IsEmpty(world.DrainPendingSounds());
    }
}

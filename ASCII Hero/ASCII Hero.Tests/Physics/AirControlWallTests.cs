using ASCII_Hero.Client.Game.Browser;
using ASCII_Hero.Client.Game.Constants;
using ASCII_Hero.Client.Game.Physics;
using ASCII_Hero.Client.Game.World;

namespace ASCII_Hero.Tests.Physics;

[TestClass]
public sealed class AirControlWallTests
{
    private const double StepSeconds = PhysicsConstants.FixedPhysicsStepSeconds;

    private static async Task<(World2D World, Body2D Wall)> CreateWallAsync(bool kinematic, bool wallOnRight)
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), kinematic ? "MovingClimbables" : "RopesAndVines");
        var wall = kinematic
            ? world.Objects.OfType<KinematicObject2D>().First(body => body.IsClimbable)
            : world.Objects.First(body => body.IsImmovable && !body.IsPassable && body.Size.X == 1 && body.Size.Y == 28);
        var player = world.Player;
        world.Objects.RemoveAll(body => body != player && body != wall);
        wall.IsPassable = false;
        wall.IsClimbable = false;
        if (wall is KinematicObject2D movingWall)
        {
            movingWall.Velocity = Vector2D.Zero;
        }
        var playerLeft = player.CollisionRects.Min(rect => rect.Left);
        var playerRight = player.CollisionRects.Max(rect => rect.Right);
        var wallLeft = wall.CollisionRects.Min(rect => rect.Left);
        var wallRight = wall.CollisionRects.Max(rect => rect.Right);
        player.Position += new Vector2D(
            x: wallOnRight ? wallLeft - playerRight + 0.01 : wallRight - playerLeft - 0.01,
            y: wall.CollisionRects.Min(rect => rect.Top) + 2 - player.CollisionRects.Min(rect => rect.Top));
        player.Velocity = Vector2D.Zero;
        return (world, wall);
    }

    private static InputState Direction(bool right)
    {
        var input = new InputState();
        input.KeyDown(right ? "ArrowRight" : "ArrowLeft");
        return input;
    }

    private static void Step(World2D world, PhysicsSystem physics, CollisionSystem collision, InputState input)
    {
        physics.Step(world, input, StepSeconds);
        collision.Resolve(world, StepSeconds);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task AirborneWallSlide_HoldingTowardStaticWallDoesNotPreventFalling(bool wallOnRight)
    {
        var (world, wall) = await CreateWallAsync(kinematic: false, wallOnRight);
        var (controlWorld, _) = await CreateWallAsync(kinematic: false, wallOnRight);
        var player = world.Player;
        var collision = new CollisionSystem();
        var controlCollision = new CollisionSystem();
        collision.Resolve(world, StepSeconds);
        controlCollision.Resolve(controlWorld, StepSeconds);
        Assert.IsTrue(player.GetContactingBodies(wallOnRight ? ContactType.SurfaceRight : ContactType.SurfaceLeft).Contains(wall));
        var startY = player.Position.Y;
        var physics = new PhysicsSystem();
        var controlPhysics = new PhysicsSystem();
        var input = Direction(wallOnRight);
        var noInput = new InputState();

        for (var i = 0; i < 30; i++)
        {
            Step(world, physics, collision, input);
            Step(controlWorld, controlPhysics, controlCollision, noInput);
        }

        Assert.IsGreaterThan(3, player.Position.Y - startY, "The player must slide down rather than stick to the wall.");
        Assert.IsGreaterThan(10, player.Velocity.Y);
        Assert.AreEqual(controlWorld.Player.Position.Y, player.Position.Y, 0.05, "Holding toward the wall should not appreciably slow the slide.");
        Assert.AreEqual(controlWorld.Player.Velocity.Y, player.Velocity.Y, 0.1);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task AirborneWallSlide_HoldingTowardWallDoesNotSlowAscent(bool wallOnRight)
    {
        var (world, wall) = await CreateWallAsync(kinematic: false, wallOnRight);
        var (controlWorld, _) = await CreateWallAsync(kinematic: false, wallOnRight);
        world.Player.Velocity = new Vector2D(0, -10);
        controlWorld.Player.Velocity = world.Player.Velocity;
        var collision = new CollisionSystem();
        var controlCollision = new CollisionSystem();
        collision.Resolve(world, StepSeconds);
        controlCollision.Resolve(controlWorld, StepSeconds);
        Assert.IsTrue(world.Player.GetContactingBodies(wallOnRight ? ContactType.SurfaceRight : ContactType.SurfaceLeft).Contains(wall));
        var startY = world.Player.Position.Y;
        var physics = new PhysicsSystem();
        var controlPhysics = new PhysicsSystem();
        var input = Direction(wallOnRight);
        var noInput = new InputState();

        for (var i = 0; i < 10; i++)
        {
            Step(world, physics, collision, input);
            Step(controlWorld, controlPhysics, controlCollision, noInput);
        }

        Assert.IsLessThan(startY, world.Player.Position.Y);
        Assert.AreEqual(controlWorld.Player.Position.Y, world.Player.Position.Y, 0.05);
        Assert.AreEqual(controlWorld.Player.Velocity.Y, world.Player.Velocity.Y, 0.1);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task AirborneWallSlide_AfterImpactContinuesFalling(bool wallOnRight)
    {
        var (world, wall) = await CreateWallAsync(kinematic: false, wallOnRight);
        var player = world.Player;
        player.Position += new Vector2D(wallOnRight ? -0.3 : 0.3, 0);
        player.Velocity = new Vector2D(wallOnRight ? 3 : -3, 4);
        var collision = new CollisionSystem();
        var physics = new PhysicsSystem();
        var input = Direction(wallOnRight);
        var side = wallOnRight ? ContactType.SurfaceRight : ContactType.SurfaceLeft;
        var startY = player.Position.Y;
        var touched = false;

        for (var i = 0; i < 30; i++)
        {
            Step(world, physics, collision, input);
            touched |= player.GetContactingBodies(side).Contains(wall);
        }

        Assert.IsTrue(touched, "The player must actually hit the wall.");
        Assert.IsGreaterThan(3, player.Position.Y - startY);
        Assert.IsGreaterThan(8, player.Velocity.Y);
    }

    [TestMethod]
    [DataRow(false, false)]
    [DataRow(false, true)]
    [DataRow(true, false)]
    [DataRow(true, true)]
    public async Task AirControl_AtImmovableWall_BlocksTowardButAllowsAway(bool kinematic, bool wallOnRight)
    {
        var (world, wall) = await CreateWallAsync(kinematic, wallOnRight);
        var player = world.Player;
        player.AddContact(wallOnRight ? ContactType.SurfaceRight : ContactType.SurfaceLeft, wall);
        var physics = new PhysicsSystem();

        physics.Step(world, Direction(wallOnRight), 0);
        Assert.AreEqual(0, player.MotorForce.X, 1e-8);
        physics.Step(world, Direction(!wallOnRight), 0);
        Assert.IsTrue(wallOnRight ? player.MotorForce.X < 0 : player.MotorForce.X > 0);
    }

    [TestMethod]
    public async Task AirControl_FreeAirAndDynamicContactRemainUnchanged()
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "Crates");
        var player = world.Player;
        var crate = world.Objects.OfType<DynamicObject2D>().First();
        var physics = new PhysicsSystem();
        var input = Direction(right: true);
        player.Velocity = Vector2D.Zero;

        physics.Step(world, input, 0);
        var freeAirForce = player.MotorForce.X;
        Assert.IsGreaterThan(0, freeAirForce);
        player.AddContact(ContactType.SurfaceRight, crate);
        physics.Step(world, input, 0);
        Assert.AreEqual(freeAirForce, player.MotorForce.X, 1e-8);
    }

    [TestMethod]
    public async Task GroundedWallContact_DoesNotSuppressGroundMotor()
    {
        var (world, wall) = await CreateWallAsync(kinematic: false, wallOnRight: true);
        var player = world.Player;
        player.AddContact(ContactType.SurfaceRight, wall);
        player.AddContact(ContactType.SurfaceBottom, wall);

        new PhysicsSystem().Step(world, Direction(right: true), 0);

        Assert.IsGreaterThan(0, player.MotorForce.X);
    }

    [TestMethod]
    public async Task AirControl_ResumesAfterLeavingWall()
    {
        var (world, wall) = await CreateWallAsync(kinematic: false, wallOnRight: true);
        var player = world.Player;
        var collision = new CollisionSystem();
        wall.Position += new Vector2D(0, -10);
        player.Position += new Vector2D(0, wall.CollisionRects.Max(rect => rect.Bottom) - player.CollisionRects.Min(rect => rect.Top) - 3);
        player.Velocity = new Vector2D(0, 10);
        collision.Resolve(world, StepSeconds);
        Assert.IsTrue(player.GetContactingBodies(ContactType.SurfaceRight).Contains(wall));
        var physics = new PhysicsSystem();
        var input = Direction(right: true);

        for (var i = 0; i < 30 && player.HasContact(ContactType.SurfaceRight); i++)
        {
            Step(world, physics, collision, input);
        }
        Assert.IsFalse(player.HasContact(ContactType.SurfaceRight));
        physics.Step(world, input, 0);

        Assert.IsGreaterThan(0, player.MotorForce.X);
    }

    [TestMethod]
    public async Task AirborneWallSlide_ApproachingKinematicWallPushesWithoutExtraMotorFriction()
    {
        var (world, wall) = await CreateWallAsync(kinematic: true, wallOnRight: true);
        var (controlWorld, controlWall) = await CreateWallAsync(kinematic: true, wallOnRight: true);
        ((KinematicObject2D)wall).Velocity = new Vector2D(-2, 0);
        ((KinematicObject2D)controlWall).Velocity = new Vector2D(-2, 0);
        var collision = new CollisionSystem();
        var controlCollision = new CollisionSystem();
        collision.Resolve(world, StepSeconds);
        controlCollision.Resolve(controlWorld, StepSeconds);
        var startX = world.Player.Position.X;
        var physics = new PhysicsSystem();
        var controlPhysics = new PhysicsSystem();
        var input = Direction(right: true);
        var noInput = new InputState();

        for (var i = 0; i < 12; i++)
        {
            Step(world, physics, collision, input);
            Step(controlWorld, controlPhysics, controlCollision, noInput);
        }

        Assert.IsLessThan(startX, world.Player.Position.X, "The moving wall must still push the player.");
        Assert.AreEqual(controlWorld.Player.Position.Y, world.Player.Position.Y, 0.15);
        Assert.AreEqual(controlWorld.Player.Position.X, world.Player.Position.X, 0.15);
    }

    [TestMethod]
    [DataRow(-2.0)]
    [DataRow(2.0)]
    public async Task MovingKinematicWall_StillPushesPlayerAndAllowsSteeringAway(double wallSpeed)
    {
        var (world, wall) = await CreateWallAsync(kinematic: true, wallOnRight: true);
        var movingWall = (KinematicObject2D)wall;
        movingWall.Velocity = new Vector2D(wallSpeed, 0);
        var player = world.Player;
        var collision = new CollisionSystem();
        collision.Resolve(world, StepSeconds);
        Assert.IsTrue(player.GetContactingBodies(ContactType.SurfaceRight).Contains(wall));
        var physics = new PhysicsSystem();
        var startX = player.Position.X;

        Step(world, physics, collision, Direction(right: false));

        Assert.IsLessThan(0, player.MotorForce.X, "Steering away must remain available.");
        if (wallSpeed < 0)
        {
            Assert.IsLessThan(startX, player.Position.X, "An approaching wall must still push the player.");
        }
        else
        {
            Assert.IsLessThan(0, player.Velocity.X, "The player can move away from a receding wall.");
        }
    }
}

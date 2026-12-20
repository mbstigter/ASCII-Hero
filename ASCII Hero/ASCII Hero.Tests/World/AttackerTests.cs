using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.Browser;
using ASCII_Hero.Client.Game.Constants;
using ASCII_Hero.Client.Game.Physics;
using ASCII_Hero.Client.Game.World;

namespace ASCII_Hero.Tests.World;

[TestClass]
public sealed class AttackerTests
{
    private const double Step = PhysicsConstants.FixedPhysicsStepSeconds;

    private static DynamicHazard2D CreateAttacker(double maxForceY = 0, bool stayOnPlatform = false)
    {
        var hazard = new DynamicHazard2D { Position = new Vector2D(10, 10), Attacker = true };
        hazard.SetPatrol(
            patrolMinX: 5, patrolMaxX: 12, cruiseSpeedX: 6,
            patrolMinY: null, patrolMaxY: null, cruiseSpeedY: 6,
            initialDirectionRight: false, maxForceY: maxForceY, stayOnPlatform: stayOnPlatform);
        return hazard;
    }

    private static void Update(DynamicHazard2D hazard, Player2D player)
    {
        hazard.UpdatePursuit(player);
        hazard.UpdatePatrolDirection(40, Step);
    }

    [TestMethod]
    public void DetectionAndRetreat_UseWeightedDistanceAndHysteresis()
    {
        var hazard = CreateAttacker();
        var player = new Player2D { Position = new Vector2D(16, 13) }; // distance sqrt(72)
        Update(hazard, player);
        Assert.AreEqual(-1.0, hazard.MoveIntentX);

        player.Position = new Vector2D(14, 13); // distance sqrt(52)
        Update(hazard, player);
        Assert.AreEqual(1.0, hazard.MoveIntentX);

        player.Position = new Vector2D(16, 13); // outside detection, inside retreat
        Update(hazard, player);
        Assert.AreEqual(1.0, hazard.MoveIntentX);

        player.Position = new Vector2D(16, 15); // beyond retreat
        Update(hazard, player);
        Assert.AreEqual(-1.0, hazard.MoveIntentX);
    }

    [TestMethod]
    [DataRow(1.0)]
    [DataRow(3.0)]
    public void Chase_AimsBodyCentreAtPlayerHead_RegardlessOfPlayerHeight(double playerHeight)
    {
        var hazard = CreateAttacker(maxForceY: 1.5);
        hazard.Size = new Vector2D(4, 3);
        var player = new Player2D { Position = new Vector2D(15, 12), Size = new Vector2D(3, playerHeight) };

        Update(hazard, player);

        Assert.AreEqual(1.0, hazard.MoveIntentX);
        var expectedForceY = (player.Position.Y - hazard.Size.Y / 2 - hazard.Position.Y)
            * GameDefaults.PatrolLevelSpringGain * hazard.PatrolForceMultiplierY;
        Assert.AreEqual(expectedForceY, hazard.PatrolForce.Y, 1e-10);
    }

    [TestMethod]
    public async Task ForestBird_ChasesStationaryPlayerWithoutWingFloorBobbing()
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "TheForest");
        var bird = world.Objects.OfType<DynamicHazard2D>().Single(body => body.Sprite.Name == "Bird/Raven");
        var floor = world.Objects.Single(body => body.MaterialName == "Earth");
        world.Objects.RemoveAll(body => body != world.Player && body != bird && body != floor);
        var physics = new PhysicsSystem();
        var collision = new CollisionSystem();
        var input = new InputState();
        physics.Reset(input);
        var minimumY = double.PositiveInfinity;
        var maximumY = double.NegativeInfinity;
        for (var i = 0; i < 600; i++)
        {
            world.Player.Position = new Vector2D(140, 18);
            world.Player.Velocity = Vector2D.Zero;
            // Keep horizontal separation to isolate vertical pursuit from player contact.
            bird.Position = new Vector2D(150, bird.Position.Y);
            bird.AdvanceAnimation(Step);
            physics.Step(world, input, Step);
            collision.Resolve(world, Step);

            Assert.IsFalse(bird.HasSurfaceContactWith(floor));
            Assert.IsFalse(bird.HasSurfaceContactWith(world.Player));
            if (i > 300)
            {
                minimumY = Math.Min(minimumY, bird.Position.Y);
                maximumY = Math.Max(maximumY, bird.Position.Y);
            }
        }

        Assert.IsGreaterThan(16.0, minimumY);
        Assert.IsLessThan(18.0, maximumY);
        Assert.IsLessThan(0.001, maximumY - minimumY);
    }

    [TestMethod]
    public void ChaseOutsideRoute_ReturnsAndCanReacquire()
    {
        var hazard = CreateAttacker();
        var player = new Player2D { Position = new Vector2D(17, 10) };
        Update(hazard, player);
        hazard.Position = new Vector2D(15, 10);
        player.Position = new Vector2D(21, 10);
        Update(hazard, player);
        Assert.AreEqual(1.0, hazard.MoveIntentX);

        player.Position = new Vector2D(30, 10);
        Update(hazard, player);
        Assert.AreEqual(-1.0, hazard.MoveIntentX);

        player.Position = new Vector2D(21, 10);
        Update(hazard, player);
        Assert.AreEqual(1.0, hazard.MoveIntentX);
    }

    [TestMethod]
    [DataRow(4.9, 1.0)]
    [DataRow(12.1, -1.0)]
    public void ReturningFlier_EntersPatrolRangeWhileStillReturningVertically(double x, double expectedDirection)
    {
        var hazard = CreateAttacker(maxForceY: 1.5);
        var player = new Player2D { Position = new Vector2D(15, 10) };
        Update(hazard, player);
        hazard.Position = new Vector2D(x, 15);
        player.Position = new Vector2D(35, 15);

        Update(hazard, player);

        Assert.AreEqual(expectedDirection, hazard.MoveIntentX);
        Assert.IsLessThan(0.0, hazard.PatrolForce.Y);
    }

    [TestMethod]
    public void ReturningFlier_PatrolsVerticallyWhileStillReturningHorizontally()
    {
        var hazard = CreateAttacker(maxForceY: 1.5);
        hazard.SetPatrol(
            patrolMinX: 5, patrolMaxX: 12, cruiseSpeedX: 6,
            patrolMinY: 5, patrolMaxY: 15, cruiseSpeedY: 6,
            initialDirectionDown: false, maxForceY: 1.5);
        var player = new Player2D { Position = new Vector2D(15, 10) };
        Update(hazard, player);
        hazard.Position = new Vector2D(15, 10);
        player.Position = new Vector2D(35, 10);

        Update(hazard, player);

        Assert.AreEqual(-1.0, hazard.MoveIntentX);
        Assert.IsLessThan(0.0, hazard.PatrolForce.Y);
    }

    [TestMethod]
    public void Chase_UsesVerticalForceOnlyWhenAvailable_AndDoesNotTurnWhenBlocked()
    {
        var player = new Player2D { Position = new Vector2D(15, 12) };
        var walker = CreateAttacker();
        var bird = CreateAttacker(maxForceY: 1.5);
        walker.AddContact(ContactType.SurfaceRight, new StaticObject2D());
        bird.AddContact(ContactType.SurfaceRight, new StaticObject2D());
        for (var i = 0; i < 200; i++)
        {
            Update(walker, player);
            Update(bird, player);
        }
        Assert.AreEqual(1.0, walker.MoveIntentX);
        Assert.AreEqual(0.0, walker.PatrolForce.Y);
        Assert.AreEqual(1.0, bird.MoveIntentX);
        Assert.IsGreaterThan(0.0, bird.PatrolForce.Y);
    }

    [TestMethod]
    public void ReturningFlier_ResumesPatrolAtGravityBalancedHoverHeight()
    {
        var hazard = CreateAttacker(maxForceY: 1.5);
        hazard.PatrolForceMultiplierY = 17;
        var player = new Player2D { Position = new Vector2D(15, 12) };
        Update(hazard, player);
        hazard.Position = new Vector2D(10, 11);
        player.Position = new Vector2D(30, 11);
        Update(hazard, player);
        Assert.AreEqual(-1.0, hazard.MoveIntentX);
        Assert.IsLessThan(0.0, hazard.PatrolForce.Y);
    }

    [TestMethod]
    public void PlatformConstraint_RemainsInForceDuringChase()
    {
        var hazard = CreateAttacker(stayOnPlatform: true);
        var platform = new StaticObject2D { Position = new Vector2D(5, 11), Size = new Vector2D(7, 1) };
        hazard.AddContact(ContactType.SurfaceBottom, platform);
        hazard.Position = new Vector2D(11, 10);
        var player = new Player2D { Position = new Vector2D(15, 10) };
        Update(hazard, player);
        Assert.AreEqual(0.0, hazard.MoveIntentX);
    }

    [TestMethod]
    public void NonAttacker_PreservesPatrolDirection()
    {
        var hazard = CreateAttacker();
        hazard.Attacker = false;
        Update(hazard, new Player2D { Position = new Vector2D(15, 10) });
        Assert.AreEqual(-1.0, hazard.MoveIntentX);
    }

    [TestMethod]
    public async Task Forest_ContainsSeparatedAttackersAndClimbableEscape()
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "TheForest");
        var scorpion = world.Objects.OfType<DynamicHazard2D>().Single(body => body.Sprite.Name == "Scorpion");
        var bird = world.Objects.OfType<DynamicHazard2D>().Single(body => body.Sprite.Name == "Bird/Raven");
        var pipe = world.Objects.OfType<StaticObject2D>().Single(body => body.Sprite.Name == "Pipe");
        var material = world.Materials.Get("Scorpion");
        Assert.AreEqual("Scorpion", scorpion.MaterialName);
        Assert.AreEqual(material.Density, scorpion.Density);
        Assert.AreEqual(material.Friction, scorpion.Friction);
        Assert.AreEqual(material.Restitution, scorpion.Restitution);
        Assert.AreEqual(material.Hardness, scorpion.Hardness);
        Assert.IsTrue(scorpion.Attacker && bird.Attacker);
        Assert.AreEqual(8.0, scorpion.AttackRange);
        Assert.AreEqual(10.0, scorpion.RetreatRange);
        Assert.IsLessThan(bird.PatrolMinX!.Value, scorpion.PatrolMaxX!.Value);
        Assert.IsTrue(pipe.IsPassable && pipe.IsClimbable);
        Assert.AreEqual(21.0, pipe.Bottom);
        Assert.IsGreaterThan(5.0, pipe.Size.Y);
        Assert.AreEqual(0.0, scorpion.PatrolMaxForceY);
        Assert.IsGreaterThan(1.0, bird.PatrolMaxForceY);
        Assert.AreEqual(13.0, bird.Position.Y);
        Assert.AreEqual(14.0, bird.AttackRange);
    }

    [TestMethod]
    [DataRow(40.0, false)]
    [DataRow(40.0, true)]
    [DataRow(60.0, false)]
    [DataRow(60.0, true)]
    public async Task ForestScorpion_AfterChaseReturnsPastEitherEdgeIntoPatrol(double outsideX, bool initialDirectionRight)
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "TheForest");
        var scorpion = world.Objects.OfType<DynamicHazard2D>().Single(body => body.Sprite.Name == "Scorpion");
        scorpion.SetPatrol(
            patrolMinX: 45, patrolMaxX: 55, cruiseSpeedX: 6,
            patrolMinY: null, patrolMaxY: null, cruiseSpeedY: 6,
            initialDirectionRight: initialDirectionRight);
        world.Player.Position = scorpion.Position;
        scorpion.UpdatePursuit(world.Player);
        scorpion.Position = new Vector2D(outsideX, 18);
        scorpion.Velocity = Vector2D.Zero;
        world.Player.Position = new Vector2D(100, 18);
        var physics = new PhysicsSystem();
        var collision = new CollisionSystem();
        var input = new InputState();
        physics.Reset(input);
        var enteredInterior = false;
        var crossedEdgeAtSpeed = false;
        var edge = outsideX < 45 ? 45.0 : 55.0;
        var direction = outsideX < 45 ? 1.0 : -1.0;
        for (var i = 0; i < 180; i++)
        {
            physics.Step(world, input, Step);
            collision.Resolve(world, Step);
            world.ApplyPendingRemovals();
            if (Math.Abs(scorpion.Position.X - edge) < 0.2 && scorpion.Velocity.X * direction > 1.0)
            {
                crossedEdgeAtSpeed = true;
            }
            enteredInterior |= scorpion.Position.X > 47 && scorpion.Position.X < 53;
        }

        Assert.IsTrue(crossedEdgeAtSpeed, "The scorpion should not hesitate at the patrol boundary.");
        Assert.IsTrue(enteredInterior, $"The scorpion stopped at X={scorpion.Position.X} instead of returning to its route.");
    }

    [TestMethod]
    [DataRow(140.0)]
    [DataRow(160.0)]
    public async Task ForestBird_AfterChaseReturnsPastEitherEdgeIntoPatrol(double outsideX)
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "TheForest");
        var bird = world.Objects.OfType<DynamicHazard2D>().Single(body => body.Sprite.Name == "Bird/Raven");
        world.Player.Position = bird.Position;
        bird.UpdatePursuit(world.Player);
        bird.Position = new Vector2D(outsideX, 18);
        bird.Velocity = Vector2D.Zero;
        world.Player.Position = new Vector2D(10, 18);
        var physics = new PhysicsSystem();
        var collision = new CollisionSystem();
        var input = new InputState();
        physics.Reset(input);
        var enteredInterior = false;
        var crossedEdgeAtSpeed = false;
        var edge = outsideX < 145 ? 145.0 : 155.0;
        var direction = outsideX < 145 ? 1.0 : -1.0;
        for (var i = 0; i < 180; i++)
        {
            physics.Step(world, input, Step);
            collision.Resolve(world, Step);
            world.ApplyPendingRemovals();
            if (Math.Abs(bird.Position.X - edge) < 0.2 && bird.Velocity.X * direction > 1.0)
            {
                crossedEdgeAtSpeed = true;
            }
            enteredInterior |= bird.Position.X > 147 && bird.Position.X < 153;
        }

        Assert.IsTrue(crossedEdgeAtSpeed, "The bird should not hesitate at the patrol boundary.");
        Assert.IsTrue(enteredInterior, "The bird should resume patrolling beyond the near route edge.");
    }

    [TestMethod]
    public async Task ForestBird_PhysicsMovesDownTowardPlayer()
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "TheForest");
        var bird = world.Objects.OfType<DynamicHazard2D>().Single(body => body.Sprite.Name == "Bird/Raven");
        var controlWorld = await World2D.LoadAsync(new DiskAssetFileProvider(), "TheForest");
        var controlBird = controlWorld.Objects.OfType<DynamicHazard2D>().Single(body => body.Sprite.Name == "Bird/Raven");
        controlBird.Attacker = false;
        world.Player.Position = new Vector2D(bird.Position.X, 18);
        controlWorld.Player.Position = world.Player.Position;
        var initialY = bird.Position.Y;
        Assert.IsLessThanOrEqualTo(world.Player.Position.Y, bird.Bottom);
        var physics = new PhysicsSystem();
        var controlPhysics = new PhysicsSystem();
        var input = new InputState();
        physics.Reset(input);
        controlPhysics.Reset(input);
        for (var i = 0; i < 10; i++)
        {
            physics.Step(world, input, Step);
            controlPhysics.Step(controlWorld, input, Step);
        }
        Assert.IsGreaterThan(initialY, bird.Position.Y);
        Assert.IsGreaterThan(controlBird.Position.Y, bird.Position.Y);
    }

    private sealed class OverrideProvider(string settings) : IAssetFileProvider
    {
        private readonly DiskAssetFileProvider _disk = new();

        public async Task<string?> TryReadTextAsync(string relativePath)
        {
            var content = await _disk.TryReadTextAsync(relativePath);
            return relativePath.EndsWith("TheForest_objects.ini", StringComparison.Ordinal)
                ? content!.Replace("AttackRange = 14 ; Spots players passing below from its higher patrol", "", StringComparison.Ordinal)
                    .Replace("Attacker = true", settings, StringComparison.Ordinal)
                : content;
        }
    }

    [TestMethod]
    public async Task Loader_UsesCustomRangeToCalculateDefaultRetreat()
    {
        var world = await World2D.LoadAsync(new OverrideProvider("Attacker = true\nAttackRange = 4"), "TheForest");
        Assert.IsTrue(world.Objects.OfType<DynamicHazard2D>().All(body => body.AttackRange == 4 && body.RetreatRange == 5));
    }

    [TestMethod]
    [DataRow("Attacker = maybe")]
    [DataRow("Attacker = true\nAttackRange = 0")]
    [DataRow("Attacker = true\nAttackRange = Infinity")]
    [DataRow("Attacker = true\nAttackRange = 8\nRetreatRange = 8")]
    [DataRow("Attacker = true\nRetreatRange = -1")]
    [DataRow("Attacker = true\nPatrol = false")]
    public async Task Loader_RejectsInvalidAttackerSettings(string settings)
    {
        await Assert.ThrowsExactlyAsync<FormatException>(() => World2D.LoadAsync(new OverrideProvider(settings), "TheForest"));
    }
}

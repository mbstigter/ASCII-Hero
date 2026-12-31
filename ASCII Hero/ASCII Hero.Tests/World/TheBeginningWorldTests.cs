using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.Browser;
using ASCII_Hero.Client.Game.Constants;
using ASCII_Hero.Client.Game.Physics;
using ASCII_Hero.Client.Game.Rendering;
using ASCII_Hero.Client.Game.World;

namespace ASCII_Hero.Tests.World;

[TestClass]
public sealed class TheBeginningWorldTests
{
    [TestMethod]
    public async Task Opening_HasThreeRisingEarthLedgesAndTheirRewardsInTheInitialView()
    {
        var provider = new DiskAssetFileProvider();
        Assert.AreEqual("TheBeginning1", (await WorldCatalog.LoadWorldNamesAsync(provider))[0]);
        Assert.AreEqual("The Beginning, Part 1", (await WorldCatalog.LoadAsync(provider, "TheBeginning1")).Title);
        var world = await World2D.LoadAsync(provider, "TheBeginning1");
        var earth = world.Objects.OfType<StaticObject2D>().Where(body => body.MaterialName == "Earth").ToArray();
        var floor = Assert.ContainsSingle(earth.Where(body => body.Size.X == world.WidthCells));
        var ledges = earth.Where(body => body != floor).OrderBy(body => body.Position.X).ToArray();
        Assert.HasCount(3, ledges);
        var diamonds = world.Objects.OfType<Collectable2D>().Where(item => item.Type == CollectableType.Diamond).ToArray();
        Assert.HasCount(12, diamonds);
        var ring = Assert.ContainsSingle(world.Objects.OfType<Collectable2D>().Where(item => item.Type == CollectableType.Ring));
        var globalSettings = IniDocument.Parse((await new DiskAssetFileProvider().TryReadTextAsync("Assets/Global/Settings.ini"))!);
        Assert.IsTrue(int.TryParse(globalSettings.TryGetValue("Render", "ViewportColumns"), out var viewportWidth));
        Assert.IsTrue(int.TryParse(globalSettings.TryGetValue("Render", "ViewportRows"), out var viewportHeight));
        var camera = new Camera();
        camera.ApplySettings(globalSettings, viewportWidth, viewportHeight);
        var bounds = world.Player.PhysicalBounds;
        camera.SnapTo(new Vector2D(bounds.X, bounds.Y), new Vector2D(bounds.Width, bounds.Height), world.WidthCells, world.HeightCells, viewportWidth, viewportHeight);

        for (var index = 0; index < ledges.Length; index++)
        {
            var ledge = ledges[index];
            Assert.AreEqual(new Vector2D(7, 1), ledge.Size);
            Assert.AreEqual(34 + 12 * index, ledge.Position.X);
            Assert.AreEqual(floor.Position.Y - 5 - 2 * index, ledge.Position.Y);
            Assert.IsFalse(ledge.IsPassable);
            var pickups = diamonds.Where(diamond => diamond.Position.X >= ledge.Position.X && diamond.Right <= ledge.Right).OrderBy(diamond => diamond.Position.X).ToArray();
            Assert.HasCount(3, pickups);
            Assert.IsTrue(pickups.All(diamond => diamond.Position.Y == ledge.Position.Y - 2));
            Assert.AreEqual(2, pickups[1].Position.X - pickups[0].Position.X);
            Assert.AreEqual(2, pickups[2].Position.X - pickups[1].Position.X);
            Assert.IsGreaterThan(world.Player.PhysicalBounds.Right, ledge.Position.X);
            Assert.IsLessThan(camera.Position.X + viewportWidth - camera.HorizontalEdgeMarginCells, ledge.Right);
            Assert.IsTrue(ledge.Position.Y >= camera.Position.Y && ledge.Bottom <= camera.Position.Y + viewportHeight);
        }
        Assert.AreEqual(new Vector2D(60, 7), ring.Position);
        Assert.IsTrue(ring.Position.X >= ledges[2].Position.X && ring.Right <= ledges[2].Right);
        Assert.IsLessThan(ledges[2].Position.Y, ring.Bottom);
        Assert.IsTrue(ring.Position.Y >= camera.Position.Y && ring.Right <= camera.Position.X + viewportWidth);
    }

    [TestMethod]
    public async Task Opening_JumpsReachLedgesAndCollectTheRing()
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "TheBeginning1");
        // The lovebirds can knock the player off course; this checks the ledges on their own.
        world.Objects.RemoveAll(body => body is DynamicObject2D { IsPatrolling: true });
        var ledges = world.Objects.OfType<StaticObject2D>().Where(body => body.MaterialName == "Earth" && body.Size.X == 7).OrderBy(body => body.Position.X).ToArray();
        var ring = Assert.ContainsSingle(world.Objects.OfType<Collectable2D>().Where(item => item.Type == CollectableType.Ring));
        var physics = new PhysicsSystem();
        var collision = new CollisionSystem();
        var input = new InputState();
        var globalSettings = IniDocument.Parse((await new DiskAssetFileProvider().TryReadTextAsync("Assets/Global/Settings.ini"))!);
        var viewportWidth = int.Parse(globalSettings.TryGetValue("Render", "ViewportColumns")!);
        var viewportHeight = int.Parse(globalSettings.TryGetValue("Render", "ViewportRows")!);
        var camera = new Camera();
        camera.ApplySettings(globalSettings, viewportWidth, viewportHeight);
        var initialBounds = world.Player.PhysicalBounds;
        camera.SnapTo(new Vector2D(initialBounds.X, initialBounds.Y), new Vector2D(initialBounds.Width, initialBounds.Height), world.WidthCells, world.HeightCells, viewportWidth, viewportHeight);
        var initialCameraPosition = camera.Position;
        const double dt = PhysicsConstants.FixedPhysicsStepSeconds;
        void Step()
        {
            physics.Step(world, input, dt);
            collision.Resolve(world, dt);
            world.ApplyPendingRemovals();
            var bounds = world.Player.PhysicalBounds;
            camera.Follow(new Vector2D(bounds.X, bounds.Y), new Vector2D(bounds.Width, bounds.Height), world.WidthCells, world.HeightCells, viewportWidth, viewportHeight, dt);
            Assert.AreEqual(initialCameraPosition, camera.Position, "The introductory jumps should not scroll the camera.");
        }

        for (var i = 0; i < 10; i++) Step();
        Assert.IsTrue(world.Player.IsGrounded);
        input.KeyDown("ArrowRight");
        for (var i = 0; i < 300 && world.Player.PhysicalBounds.X + world.Player.PhysicalBounds.Width / 2 < ledges[0].Position.X - 9; i++) Step();
        Assert.IsGreaterThanOrEqualTo(ledges[0].Position.X - 9, world.Player.PhysicalBounds.X + world.Player.PhysicalBounds.Width / 2);
        foreach (var ledge in ledges)
        {
            input.KeyDown("ArrowRight");
            input.KeyDown("Space");
            Step();
            Assert.IsLessThan(0, world.Player.Velocity.Y, $"Jump toward ledge ({ledge.Position.X}, {ledge.Position.Y}) was blocked at ({world.Player.Position.X}, {world.Player.Position.Y}).");
            input.KeyUp("Space");
            for (var i = 0; i < 120 && !world.Player.IsGrounded; i++)
            {
                if (world.Player.PhysicalBounds.X + world.Player.PhysicalBounds.Width / 2 >= ledge.Position.X + 1.5)
                {
                    input.KeyUp("ArrowRight");
                }
                Step();
            }
            input.KeyUp("ArrowRight");
            Assert.IsTrue(world.Player.IsGrounded, $"Player at ({world.Player.Position.X}, {world.Player.Position.Y}) did not land on ledge ({ledge.Position.X}, {ledge.Position.Y}); velocity ({world.Player.Velocity.X}, {world.Player.Velocity.Y}).");
            Assert.AreEqual(ledge.Position.Y, world.Player.Bottom, 0.1, $"Player landed at ({world.Player.Position.X}, {world.Player.Position.Y}) rather than on ledge ({ledge.Position.X}, {ledge.Position.Y}).");
            if (ledge != ledges[^1])
            {
                input.KeyDown("ArrowLeft");
                for (var i = 0; i < 60 && world.Player.PhysicalBounds.X + world.Player.PhysicalBounds.Width / 2 > ledge.Position.X + 2; i++) Step();
                input.KeyUp("ArrowLeft");
                input.KeyDown("ArrowRight");
                for (var i = 0; i < 10; i++) Step();
            }
        }

        Assert.DoesNotContain(ring, world.Objects, "Climbing to the third ledge should collect the ring.");
    }

    [TestMethod]
    public async Task Opening_LovebirdsNearlyMeetAndTheRightOneBrieflyLeavesTheView()
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "TheBeginning1");
        var birds = world.Objects.OfType<DynamicObject2D>().Where(body => body.IsPatrolling).OrderBy(body => body.Position.X).ToArray();
        Assert.HasCount(2, birds);
        var (left, right) = (birds[0], birds[1]);
        var physics = new PhysicsSystem();
        var collision = new CollisionSystem();
        var input = new InputState();
        var closest = double.MaxValue;
        var closestAfterParting = double.MaxValue;
        var furthestRight = 0.0;

        // Forty seconds covers more than two full round trips.
        for (var step = 0; step < 40 / PhysicsConstants.FixedPhysicsStepSeconds; step++)
        {
            physics.Step(world, input, PhysicsConstants.FixedPhysicsStepSeconds);
            collision.Resolve(world, PhysicsConstants.FixedPhysicsStepSeconds);
            var gap = right.Position.X - left.Right;
            closest = Math.Min(closest, gap);
            if (step * PhysicsConstants.FixedPhysicsStepSeconds > 10)
            {
                closestAfterParting = Math.Min(closestAfterParting, gap);
            }

            furthestRight = Math.Max(furthestRight, right.Position.X);
            Assert.IsLessThan(left.Position.Y, right.Position.Y, "The right lovebird should fly higher.");
        }

        Assert.IsGreaterThan(0, closest, "The lovebirds should never touch.");
        Assert.IsLessThan(3, closestAfterParting, "The lovebirds should keep nearly meeting.");
        Assert.IsGreaterThanOrEqualTo(80, furthestRight, "The right lovebird should leave the opening view.");
    }

    [TestMethod]
    [DataRow(true, DisplayName = "Left lovebird, jumping from the floor")]
    [DataRow(false, DisplayName = "Right lovebird, jumping from the third ledge")]
    public async Task Opening_PlayerCanBumpALovebirdWhichThenReturnsToItsPath(bool bumpLeft)
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "TheBeginning1");
        var birds = world.Objects.OfType<DynamicObject2D>().Where(body => body.IsPatrolling).OrderBy(body => body.Position.X).ToArray();
        var bird = birds[bumpLeft ? 0 : 1];
        var physics = new PhysicsSystem();
        var collision = new CollisionSystem();
        var input = new InputState();
        void Step()
        {
            physics.Step(world, input, PhysicsConstants.FixedPhysicsStepSeconds);
            collision.Resolve(world, PhysicsConstants.FixedPhysicsStepSeconds);
            world.ApplyPendingRemovals();
        }

        for (var i = 0; i < 60; i++) Step();
        // The left lovebird has to be clear of the first ledge, or the player bumps their head on it.
        for (var i = 0; bumpLeft && i < 600 && bird.Position.X > 26; i++) Step();
        var cruisingY = bird.Position.Y;
        var standingY = bumpLeft ? world.Player.Position.Y : 14 - world.Player.Size.Y;
        // Stand just ahead of the bird, so it arrives overhead during the jump.
        world.Player.Position = new Vector2D(bird.Position.X + (bumpLeft ? -2 : 2), standingY);
        world.Player.Velocity = Vector2D.Zero;
        input.KeyDown("Space");
        Step();
        input.KeyUp("Space");
        var largestDeviation = 0.0;
        for (var i = 0; i < 120; i++)
        {
            Step();
            largestDeviation = Math.Max(largestDeviation, Math.Abs(bird.Position.Y - cruisingY));
        }

        Assert.IsGreaterThan(0.5, largestDeviation, $"The player should bump the bird (cruising at {cruisingY}).");
        world.Player.Position = new Vector2D(1, 20);
        world.Player.Velocity = Vector2D.Zero;
        for (var i = 0; i < 600; i++) Step();
        Assert.AreEqual(cruisingY, bird.Position.Y, 0.5, "The bird should return to its height.");
        Assert.IsTrue(bird.IsPatrolling);
    }

    [TestMethod]
    public async Task Opening_DiamondsCanBeCollectedByWalkingAcrossEachLedge()
    {
        for (var index = 0; index < 3; index++)
        {
            var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "TheBeginning1");
            var ledge = world.Objects.OfType<StaticObject2D>().Where(body => body.MaterialName == "Earth" && body.Size.X == 7).OrderBy(body => body.Position.X).ElementAt(index);
            var diamonds = world.Objects.OfType<Collectable2D>().Where(item => item.Type == CollectableType.Diamond && item.Position.X >= ledge.Position.X && item.Right <= ledge.Right).ToArray();
            Assert.HasCount(3, diamonds);
            world.Player.Position = new Vector2D(ledge.Position.X - 1, ledge.Position.Y - world.Player.Size.Y);
            world.Player.Velocity = Vector2D.Zero;
            var physics = new PhysicsSystem();
            var collision = new CollisionSystem();
            var input = new InputState();
            input.KeyDown("ArrowRight");
            for (var step = 0; step < 60 && diamonds.Any(world.Objects.Contains); step++)
            {
                physics.Step(world, input, PhysicsConstants.FixedPhysicsStepSeconds);
                collision.Resolve(world, PhysicsConstants.FixedPhysicsStepSeconds);
                world.ApplyPendingRemovals();
            }
            Assert.IsTrue(diamonds.All(diamond => !world.Objects.Contains(diamond)), $"Not all diamonds were collected on ledge {index + 1}.");
        }
    }
}

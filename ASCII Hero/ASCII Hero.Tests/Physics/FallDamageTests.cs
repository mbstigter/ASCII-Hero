using ASCII_Hero.Client.Game.Browser;
using ASCII_Hero.Client.Game.Constants;
using ASCII_Hero.Client.Game.Physics;
using ASCII_Hero.Client.Game.World;

namespace ASCII_Hero.Tests.Physics;

/// <summary>
/// Landing hard enough on an ordinary surface costs the player <see cref="Player2D.FallDamage"/>;
/// ordinary landings and stomps on hazards do not.
/// </summary>
[TestClass]
public sealed class FallDamageTests
{
    private const double Penetration = 0.1;
    private static readonly string[] expectedArray0 = ["died"];
    private static readonly string[] expectedArray = ["PlayerDeath"];
    private static readonly string[] expected = ["PlayerHurt"];

    /// <summary>Loads the Crates world and lets the player settle on the floor.</summary>
    private static async Task<World2D> LoadGroundedPlayerAsync()
    {
        var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "Crates");
        var input = new InputState();
        var physics = new PhysicsSystem();
        var collision = new CollisionSystem();
        physics.Reset(input);
        for (var i = 0; i < 300; i++)
        {
            physics.Step(world, input, PhysicsConstants.FixedPhysicsStepSeconds);
            collision.Resolve(world, PhysicsConstants.FixedPhysicsStepSeconds);
            world.ApplyPendingRemovals();
        }

        Assert.IsTrue(world.Player.IsGrounded, "the player should have settled on the floor");

        // The Crates world spawns the player in the air; start each test from a full bar.
        world.Player.Health = GameDefaults.PlayerFullHealth;
        return world;
    }

    /// <summary>Resolves the player arriving on the surface it rests on at <paramref name="speed"/>.</summary>
    private static void LandAt(World2D world, double speed)
    {
        var player = world.Player;
        player.Position = new Vector2D(player.Position.X, player.Position.Y + Penetration);
        player.Velocity = new Vector2D(0, speed);
        new CollisionSystem().Resolve(world, PhysicsConstants.FixedPhysicsStepSeconds);
        world.ApplyPendingRemovals();
    }

    [TestMethod]
    public void DefaultFallDamageImpactSpeed_MatchesTenCellDropAtDefaultGravity()
    {
        Assert.AreEqual(Math.Sqrt(2 * PhysicsConstants.DefaultGravity * 10), GameDefaults.DefaultFallDamageImpactSpeed, 1e-9);
        Assert.IsLessThan(GameDefaults.DefaultFallDamageImpactSpeed, GameDefaults.GroundJumpSpeed, "landing from a plain jump must stay safe");
    }

    [TestMethod]
    public async Task HighJump_RoughlyDoublesHeightAndReturnsSafely()
    {
        var heights = new List<double>();
        foreach (var boosted in new[] { false, true })
        {
            var world = await World2D.LoadAsync(new DiskAssetFileProvider(), "TheForest");
            var player = world.Player;
            var floor = world.Objects.First(body => body.MaterialName == "Earth");
            world.Objects.RemoveAll(body => body != player && body != floor);
            player.Position = new Vector2D(20, 18);
            player.Velocity = Vector2D.Zero;
            var collision = new CollisionSystem();
            var input = new InputState();
            var physics = new PhysicsSystem();
            physics.Step(world, input, PhysicsConstants.FixedPhysicsStepSeconds);
            collision.Resolve(world, PhysicsConstants.FixedPhysicsStepSeconds);
            Assert.IsTrue(player.IsGrounded);
            var startY = player.Position.Y;
            var highestY = startY;
            if (boosted)
            {
                player.StartHighJump(8);
            }
            input.KeyDown("Space");
            physics.Step(world, input, PhysicsConstants.FixedPhysicsStepSeconds);
            collision.Resolve(world, PhysicsConstants.FixedPhysicsStepSeconds);
            input.KeyUp("Space");
            for (var i = 0; i < 300 && !player.IsGrounded; i++)
            {
                physics.Step(world, input, PhysicsConstants.FixedPhysicsStepSeconds);
                collision.Resolve(world, PhysicsConstants.FixedPhysicsStepSeconds);
                highestY = Math.Min(highestY, player.Position.Y);
            }
            Assert.IsTrue(player.IsGrounded);
            Assert.AreEqual(GameDefaults.PlayerFullHealth, player.Health, 1e-9);
            heights.Add(startY - highestY);
        }
        Assert.IsGreaterThan(1.8 * heights[0], heights[1]);
        Assert.IsLessThan(2.1 * heights[0], heights[1]);
    }

    [TestMethod]
    public async Task HighJump_RaisesFallThresholdOnlyWhileActive()
    {
        var world = await LoadGroundedPlayerAsync();
        var player = world.Player;
        player.StartHighJump(8);
        LandAt(world, player.FallDamageImpactSpeed * 1.1);
        Assert.AreEqual(GameDefaults.PlayerFullHealth, player.Health, 1e-9);
        LandAt(world, player.FallDamageImpactSpeed * (GameDefaults.HighJumpMultiplier + 0.1));
        Assert.AreEqual(GameDefaults.PlayerFullHealth - player.FallDamage, player.Health, 1e-9);
        player.Recovery.Clear();
        player.TickPowerUps(8);
        LandAt(world, player.FallDamageImpactSpeed * 1.1);
        Assert.AreEqual(GameDefaults.PlayerFullHealth - 2 * player.FallDamage, player.Health, 1e-9);
    }

    [TestMethod]
    public async Task HardLanding_RemovesFallDamage()
    {
        var world = await LoadGroundedPlayerAsync();
        var player = world.Player;
        player.HurtSoundName = "PlayerHurt";
        player.KillSoundName = "PlayerDeath";
        world.DrainPendingSounds();

        LandAt(world, player.FallDamageImpactSpeed * 1.2);

        Assert.AreEqual(GameDefaults.PlayerFullHealth - GameDefaults.DefaultFallDamage, player.Health, 1e-9);
        Assert.AreEqual(player.Recovery.DurationSeconds, player.Recovery.RemainingSeconds, 1e-9);
        CollectionAssert.AreEqual(expected, world.DrainPendingSounds().ToArray());
    }

    [TestMethod]
    public async Task OrdinaryLanding_DoesNotHurt()
    {
        var world = await LoadGroundedPlayerAsync();
        var player = world.Player;
        player.HurtSoundName = "PlayerHurt";
        player.KillSoundName = "PlayerDeath";
        world.DrainPendingSounds();

        LandAt(world, player.FallDamageImpactSpeed * 0.8);

        Assert.AreEqual(GameDefaults.PlayerFullHealth, player.Health);
        Assert.IsEmpty(world.DrainPendingSounds());
    }

    [TestMethod]
    public async Task RestingAfterHardLanding_HurtsOnlyOnce()
    {
        var world = await LoadGroundedPlayerAsync();
        var player = world.Player;
        LandAt(world, player.FallDamageImpactSpeed * 1.2);

        var input = new InputState();
        var physics = new PhysicsSystem();
        var collision = new CollisionSystem();
        physics.Reset(input);
        for (var i = 0; i < 60; i++)
        {
            physics.Step(world, input, PhysicsConstants.FixedPhysicsStepSeconds);
            collision.Resolve(world, PhysicsConstants.FixedPhysicsStepSeconds);
        }

        Assert.AreEqual(GameDefaults.PlayerFullHealth - GameDefaults.DefaultFallDamage, player.Health, 1e-9);
    }

    [TestMethod]
    public async Task HardLandingWithLastHealth_CostsALife()
    {
        var world = await LoadGroundedPlayerAsync();
        var player = world.Player;
        player.Health = GameDefaults.DefaultFallDamage / 2;
        player.HurtSoundName = "PlayerHurt";
        player.KillSoundName = "PlayerDeath";
        var lives = player.Lives;
        world.DrainPendingSounds();

        LandAt(world, player.FallDamageImpactSpeed * 1.2);

        Assert.AreEqual(0.0, player.Health);
        Assert.AreEqual(lives - 1, player.Lives);
        Assert.AreEqual(PendingTransition.Death, world.PendingTransition);
        CollectionAssert.AreEqual(expectedArray, world.DrainPendingSounds().ToArray());
    }

    [TestMethod]
    public async Task FatalHardLanding_ShowsOnlyDiedEffect()
    {
        var world = await LoadGroundedPlayerAsync();
        var player = world.Player;
        player.HurtEffectClipName = "hurt";
        player.Health = GameDefaults.DefaultFallDamage / 2;

        LandAt(world, player.FallDamageImpactSpeed * 1.2);

        var effectClips = world.Objects.OfType<EffectInstance2D>().Select(effect => effect.Clip.Name).ToList();
        CollectionAssert.AreEqual(expectedArray0, effectClips);
    }

    [TestMethod]
    public async Task HardLandingDuringRecovery_DoesNotHurt()
    {
        var world = await LoadGroundedPlayerAsync();
        var player = world.Player;
        player.Recovery.Start();

        LandAt(world, player.FallDamageImpactSpeed * 1.2);

        Assert.AreEqual(GameDefaults.PlayerFullHealth, player.Health, 1e-9);
    }
}

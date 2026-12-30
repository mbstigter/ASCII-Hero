using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.Browser;
using ASCII_Hero.Client.Game.Constants;
using ASCII_Hero.Client.Game.Physics;
using ASCII_Hero.Client.Game.Rendering;
using ASCII_Hero.Client.Game.World;

namespace ASCII_Hero.Tests.Physics;

[TestClass]
public sealed class PowerUpTests
{
    private sealed class DurationProvider(string value) : IAssetFileProvider
    {
        private readonly DiskAssetFileProvider _disk = new();

        public async Task<string?> TryReadTextAsync(string path)
        {
            var text = await _disk.TryReadTextAsync(path);
            return text is not null && path.EndsWith("TheForest_objects.ini", StringComparison.Ordinal)
                ? text.Replace("Type = Invincibility", $"Type = Invincibility\nDurationSeconds = {value}", StringComparison.Ordinal)
                    .Replace("Type = SpeedBoost", $"Type = SpeedBoost\nDurationSeconds = {value}", StringComparison.Ordinal)
                    .Replace("Type = HighJump", $"Type = HighJump\nDurationSeconds = {value}", StringComparison.Ordinal)
                : text;
        }
    }

    private sealed class InvincibilityTintProvider(string replacement) : IAssetFileProvider
    {
        private readonly DiskAssetFileProvider _disk = new();

        public async Task<string?> TryReadTextAsync(string path)
        {
            var text = await _disk.TryReadTextAsync(path);
            if (text is null || !path.EndsWith("Player_settings.ini", StringComparison.Ordinal))
            {
                return text;
            }

            const string original = "[Animation.invincibility]\nTintColor = J\nTintAlternateColor = I\nTintThirdColor = Normal\nTintBlinkSeconds = 0.1";
            text = text.ReplaceLineEndings("\n");
            if (!text.Contains(original, StringComparison.Ordinal))
            {
                throw new InvalidOperationException("The player invincibility tint settings were not found.");
            }
            return text.Replace(original, replacement, StringComparison.Ordinal);
        }
    }

    private static async Task<World2D> LoadForestAsync() =>
        await World2D.LoadAsync(new DiskAssetFileProvider(), "TheForest");

    [TestMethod]
    [DataRow(CollectableType.Invincibility)]
    [DataRow(CollectableType.SpeedBoost)]
    [DataRow(CollectableType.HighJump)]
    public async Task Pickup_ActivatesForEightSecondsAndIsRemoved(CollectableType type)
    {
        var world = await LoadForestAsync();
        var pickup = world.Objects.OfType<Collectable2D>().Single(item => item.Type == type);
        Assert.AreEqual(8.0, pickup.PowerUpDurationSeconds);
        world.Player.Position = new Vector2D(pickup.Position.X - 1, pickup.Position.Y - 1);
        new CollisionSystem().Resolve(world, 0);
        world.ApplyPendingRemovals();

        Assert.DoesNotContain(pickup, world.Objects);
        var remaining = type switch
        {
            CollectableType.Invincibility => world.Player.InvincibilityRemainingSeconds,
            CollectableType.SpeedBoost => world.Player.SpeedBoostRemainingSeconds,
            CollectableType.HighJump => world.Player.HighJumpRemainingSeconds,
            _ => throw new InvalidOperationException(),
        };
        Assert.AreEqual(8.0, remaining, 1e-9);
    }

    [TestMethod]
    public async Task DurationOverride_LoadsAndRefreshesRatherThanStacks()
    {
        var world = await World2D.LoadAsync(new DurationProvider("5.5"), "TheForest");
        var pickup = world.Objects.OfType<Collectable2D>().Single(item => item.Type == CollectableType.Invincibility);
        var speed = world.Objects.OfType<Collectable2D>().Single(item => item.Type == CollectableType.SpeedBoost);
        var jump = world.Objects.OfType<Collectable2D>().Single(item => item.Type == CollectableType.HighJump);
        Assert.AreEqual(5.5, pickup.PowerUpDurationSeconds, 1e-9);
        Assert.AreEqual(5.5, speed.PowerUpDurationSeconds, 1e-9);
        Assert.AreEqual(5.5, jump.PowerUpDurationSeconds, 1e-9);
        world.Player.StartHighJump(10);
        world.Player.TickPowerUps(1);
        InteractionHandler.OnCollected(world, world.Player, jump);
        Assert.AreEqual(5.5, world.Player.HighJumpRemainingSeconds, 1e-9);
        Assert.AreEqual(0, world.Player.HighJumpElapsedSeconds, 1e-9);
        world.Player.StartSpeedBoost(10);
        InteractionHandler.OnCollected(world, world.Player, speed);
        Assert.AreEqual(5.5, world.Player.SpeedBoostRemainingSeconds, 1e-9);
        world.Player.StartInvincibility(10);
        world.Player.TickPowerUps(1);
        InteractionHandler.OnCollected(world, world.Player, pickup);
        Assert.AreEqual(5.5, world.Player.InvincibilityRemainingSeconds, 1e-9);
        Assert.AreEqual(0, world.Player.InvincibilityElapsedSeconds, 1e-9);
    }

    [TestMethod]
    [DataRow("0")]
    [DataRow("-1")]
    [DataRow("NaN")]
    [DataRow("Infinity")]
    [DataRow("bad")]
    public async Task DurationOverride_RejectsInvalidValues(string value)
    {
        await Assert.ThrowsExactlyAsync<FormatException>(() => World2D.LoadAsync(new DurationProvider(value), "TheForest"));
    }

    [TestMethod]
    public async Task Invincibility_BlocksBothDamageKindsUntilItExpires()
    {
        var world = await LoadForestAsync();
        var player = world.Player;
        var hazard = world.Objects.OfType<DynamicHazard2D>().First();
        player.StartInvincibility(3);
        var health = player.Health;
        world.DrainPendingSounds();

        InteractionHandler.OnHazardHit(world, player, hazard);
        InteractionHandler.OnHardLanding(world, player);
        Assert.AreEqual(health, player.Health, 1e-9);
        Assert.IsFalse(player.Recovery.IsActive);
        Assert.IsEmpty(world.DrainPendingSounds());

        player.TickPowerUps(2.99);
        Assert.IsTrue(player.IsInvincible);
        player.TickPowerUps(0.01);
        Assert.IsFalse(player.IsInvincible);
        InteractionHandler.OnHardLanding(world, player);
        Assert.AreEqual(health - player.FallDamage, player.Health, 1e-9);
    }

    [TestMethod]
    public async Task HazardStillTouching_DamagesPlayerWhenInvincibilityExpires()
    {
        var world = await LoadForestAsync();
        var player = world.Player;
        var sprite = world.Objects.OfType<Collectable2D>().Single(item => item.Type == CollectableType.Invincibility).Sprite;
        world.Objects.RemoveAll(body => body != player);
        player.Position = new Vector2D(20, 10);
        player.Velocity = Vector2D.Zero;
        var hazard = new StaticHazard2D { IsPassable = true, Damage = 0.25 };
        hazard.Spawn(sprite, "default", 0, new Vector2D(21, 11));
        world.Objects.Add(hazard);
        player.StartInvincibility(0.5);
        var collision = new CollisionSystem();

        collision.Resolve(world, 0.25);
        Assert.AreEqual(1.0, player.Health, 1e-9);
        collision.Resolve(world, 0.25);
        Assert.AreEqual(0.75, player.Health, 1e-9);
    }

    [TestMethod]
    public async Task Invincibility_AlternatesBlueAndOverridesOtherEffects()
    {
        var world = await LoadForestAsync();
        var player = world.Player;
        var effect = new EffectInstance2D();
        effect.Spawn(player.Sprite, "healed", player.Position, followTarget: player);
        world.Objects.Add(effect);
        player.StartInvincibility(3);
        var animation = new AnimationSystem();

        animation.Update(world, 0);
        Assert.AreEqual('J', player.TintColor);
        player.TickPowerUps(0.11);
        animation.Update(world, 0);
        Assert.AreEqual('I', player.TintColor);
        player.TickPowerUps(0.10);
        animation.Update(world, 0);
        Assert.IsNull(player.TintColor);
        player.TickPowerUps(0.10);
        animation.Update(world, 0);
        Assert.AreEqual('J', player.TintColor);
        player.TickPowerUps(3);
        animation.Update(world, 0);
        Assert.AreEqual('F', player.TintColor);
    }

    [TestMethod]
    public async Task Invincibility_UsesConfiguredTintAndGameplayTimerAcrossRefreshAndPortals()
    {
        var provider = new InvincibilityTintProvider("[Animation.invincibility]\nTintColor = P\nTintAlternateColor = Q\nTintThirdColor = R\nTintBlinkSeconds = 0.2");
        var source = await World2D.LoadAsync(provider, "TheForest");
        var target = await World2D.LoadAsync(provider, "TheForest");
        var animation = new AnimationSystem();
        source.Player.StartInvincibility(3);
        animation.Update(source, 0);
        Assert.AreEqual('P', source.Player.TintColor);
        source.Player.TickPowerUps(0.21);
        animation.Update(source, 0);
        Assert.AreEqual('Q', source.Player.TintColor);
        source.Player.TickPowerUps(0.2);
        target.Player.CarryOverFrom(source.Player);
        animation.Update(target, 0);
        Assert.AreEqual('R', target.Player.TintColor);
        target.Player.StartInvincibility(1);
        animation.Update(target, 0);
        Assert.AreEqual('P', target.Player.TintColor);
        target.Player.TickPowerUps(1);
        animation.Update(target, 0);
        Assert.IsNull(target.Player.TintColor);
    }

    [TestMethod]
    [DataRow("[Animation.invincibility]\nTintColor = P", 'P')]
    [DataRow("[Animation.invincibility]\nTintColor = P\nTintBlinkSeconds = 0.2", 'P')]
    [DataRow("[Animation.invincibility]\nTintColor = P\nTintAlternateColor = Normal\nTintBlinkSeconds = 0.2", null)]
    public async Task Invincibility_SupportsSteadyAndNormalColorPhases(string settings, char? expected)
    {
        var world = await World2D.LoadAsync(new InvincibilityTintProvider(settings), "TheForest");
        world.Player.StartInvincibility(3);
        world.Player.TickPowerUps(0.21);
        new AnimationSystem().Update(world, 0);
        Assert.AreEqual(expected, world.Player.TintColor);
    }

    [TestMethod]
    public async Task Invincibility_NormalPhaseOverridesAnotherEffect()
    {
        var settings = "[Animation.invincibility]\nTintColor = J\nTintAlternateColor = I\nTintThirdColor = Normal\nTintBlinkSeconds = 0.1";
        var world = await World2D.LoadAsync(new InvincibilityTintProvider(settings), "TheForest");
        var effect = new EffectInstance2D();
        effect.Spawn(world.Player.Sprite, "healed", world.Player.Position, followTarget: world.Player);
        world.Objects.Add(effect);
        world.Player.StartInvincibility(3);
        world.Player.TickPowerUps(0.21);
        new AnimationSystem().Update(world, 0);
        Assert.IsNull(world.Player.TintColor);
        world.Player.TickPowerUps(0.1);
        new AnimationSystem().Update(world, 0);
        Assert.AreEqual('J', world.Player.TintColor);
    }

    [TestMethod]
    public async Task Invincibility_WithoutTintSettingsLeavesOtherEffectsVisible()
    {
        var world = await World2D.LoadAsync(new InvincibilityTintProvider(""), "TheForest");
        var effect = new EffectInstance2D();
        effect.Spawn(world.Player.Sprite, "healed", world.Player.Position, followTarget: world.Player);
        world.Objects.Add(effect);
        world.Player.StartInvincibility(3);
        new AnimationSystem().Update(world, 0);
        Assert.AreEqual('F', world.Player.TintColor);
        Assert.IsTrue(world.Player.IsInvincible);
    }

    [TestMethod]
    public async Task SpeedBoost_CyclesPickupColorsAndNormalAcrossRefreshAndPortals()
    {
        var source = await LoadForestAsync();
        var target = await LoadForestAsync();
        var animation = new AnimationSystem();
        source.Player.StartSpeedBoost(3);
        animation.Update(source, 0);
        Assert.AreEqual('L', source.Player.TintColor);
        source.Player.TickPowerUps(0.11);
        animation.Update(source, 0);
        Assert.AreEqual('K', source.Player.TintColor);
        source.Player.TickPowerUps(0.10);
        target.Player.CarryOverFrom(source.Player);
        animation.Update(target, 0);
        Assert.IsNull(target.Player.TintColor);
        target.Player.TickPowerUps(0.10);
        animation.Update(target, 0);
        Assert.AreEqual('L', target.Player.TintColor);
        target.Player.StartSpeedBoost(1);
        Assert.AreEqual(0, target.Player.SpeedBoostElapsedSeconds, 1e-9);
        animation.Update(target, 0);
        Assert.AreEqual('L', target.Player.TintColor);
        target.Player.TickPowerUps(1);
        animation.Update(target, 0);
        Assert.IsNull(target.Player.TintColor);
    }

    [TestMethod]
    public async Task InvincibilityTint_TakesPriorityOverSpeedBoostIncludingNormalPhase()
    {
        var world = await LoadForestAsync();
        world.Player.StartSpeedBoost(3);
        world.Player.StartInvincibility(0.3);
        var animation = new AnimationSystem();
        animation.Update(world, 0);
        Assert.AreEqual('J', world.Player.TintColor);
        world.Player.TickPowerUps(0.21);
        animation.Update(world, 0);
        Assert.IsNull(world.Player.TintColor);
        world.Player.TickPowerUps(0.11);
        animation.Update(world, 0);
        Assert.AreEqual('L', world.Player.TintColor);
    }

    [TestMethod]
    public async Task HighJump_CyclesTintExpiresAndRespectsPriority()
    {
        var world = await LoadForestAsync();
        var animation = new AnimationSystem();
        world.Player.StartHighJump(2);
        animation.Update(world, 0);
        Assert.AreEqual('L', world.Player.TintColor);
        world.Player.TickPowerUps(0.11);
        animation.Update(world, 0);
        Assert.AreEqual('K', world.Player.TintColor);
        world.Player.TickPowerUps(0.1);
        animation.Update(world, 0);
        Assert.IsNull(world.Player.TintColor);
        world.Player.StartSpeedBoost(0.2);
        animation.Update(world, 0);
        Assert.AreEqual('L', world.Player.TintColor);
        world.Player.StartInvincibility(0.1);
        animation.Update(world, 0);
        Assert.AreEqual('J', world.Player.TintColor);
        world.Player.TickPowerUps(0.21);
        animation.Update(world, 0);
        Assert.AreEqual('K', world.Player.TintColor);
        world.Player.TickPowerUps(2);
        animation.Update(world, 0);
        Assert.IsNull(world.Player.TintColor);
        Assert.AreEqual(1, world.Player.JumpSpeedMultiplier, 1e-9);
    }

    [TestMethod]
    public async Task PowerUps_AreIndependentCarryThroughPortalsAndClearOnRespawn()
    {
        var source = await LoadForestAsync();
        var target = await LoadForestAsync();
        source.Player.StartInvincibility(3);
        source.Player.StartSpeedBoost(5);
        source.Player.StartHighJump(5);
        source.Player.TickPowerUps(1);
        target.Player.CarryOverFrom(source.Player);
        target.EnterAt(null);
        Assert.AreEqual(2, target.Player.InvincibilityRemainingSeconds, 1e-9);
        Assert.AreEqual(4, target.Player.SpeedBoostRemainingSeconds, 1e-9);
        Assert.AreEqual(1, target.Player.InvincibilityElapsedSeconds, 1e-9);
        Assert.AreEqual(1, target.Player.SpeedBoostElapsedSeconds, 1e-9);
        Assert.AreEqual(4, target.Player.HighJumpRemainingSeconds, 1e-9);
        Assert.AreEqual(1, target.Player.HighJumpElapsedSeconds, 1e-9);
        target.Player.TickPowerUps(2);
        Assert.IsFalse(target.Player.IsInvincible);
        Assert.AreEqual(2, target.Player.MovementSpeedMultiplier, 1e-9);
        target.Respawn();
        Assert.AreEqual(0, target.Player.SpeedBoostRemainingSeconds, 1e-9);
        Assert.AreEqual(0, target.Player.SpeedBoostElapsedSeconds, 1e-9);
        Assert.AreEqual(0, target.Player.HighJumpRemainingSeconds, 1e-9);
        Assert.AreEqual(0, target.Player.HighJumpElapsedSeconds, 1e-9);
        Assert.AreEqual(1, target.Player.JumpSpeedMultiplier, 1e-9);
        Assert.AreEqual(1, target.Player.MovementSpeedMultiplier, 1e-9);
    }

    [TestMethod]
    public async Task SpeedBoost_ExpiresOnPhysicsSteps()
    {
        var world = await LoadForestAsync();
        world.Player.StartSpeedBoost(3);
        var collision = new CollisionSystem();
        collision.Resolve(world, 2.9);
        Assert.AreEqual(2, world.Player.MovementSpeedMultiplier, 1e-9);
        collision.Resolve(world, 0.11);
        Assert.AreEqual(1, world.Player.MovementSpeedMultiplier, 1e-9);
    }

    [TestMethod]
    public async Task SpeedBoost_DoublesHorizontalAndVerticalSwimmingMotorTargets()
    {
        var control = await LoadForestAsync();
        var boosted = await LoadForestAsync();
        var input = new InputState();
        input.KeyDown("ArrowRight");
        input.KeyDown("ArrowUp");
        foreach (var world in new[] { control, boosted })
        {
            world.Player.CurrentMedium = world.Materials.Get("Water");
            world.Player.Velocity = Vector2D.Zero;
        }
        boosted.Player.StartSpeedBoost(3);
        new PhysicsSystem().Step(control, input, 0);
        new PhysicsSystem().Step(boosted, input, 0);
        Assert.IsTrue(control.Player.IsSwimming);
        Assert.IsTrue(boosted.Player.IsSwimming);
        Assert.AreEqual(control.Player.MotorForce.X * 2, boosted.Player.MotorForce.X, 1e-8);
        Assert.AreEqual(control.Player.MotorForce.Y * 2, boosted.Player.MotorForce.Y, 1e-8);
    }

    [TestMethod]
    public async Task SpeedBoost_IncreasesActualWalkingSpeedDuringPhysics()
    {
        var control = await LoadForestAsync();
        var boosted = await LoadForestAsync();
        var input = new InputState();
        input.KeyDown("ArrowRight");
        foreach (var world in new[] { control, boosted })
        {
            var player = world.Player;
            var floor = world.Objects.First(body => body.MaterialName == "Earth");
            world.Objects.RemoveAll(body => body != player && body != floor);
            player.Position = new Vector2D(20, 18);
            player.Velocity = Vector2D.Zero;
            new CollisionSystem().Resolve(world, 0);
        }
        boosted.Player.StartSpeedBoost(3);
        foreach (var world in new[] { control, boosted })
        {
            var physics = new PhysicsSystem();
            var collision = new CollisionSystem();
            for (var i = 0; i < 120; i++)
            {
                physics.Step(world, input, PhysicsConstants.FixedPhysicsStepSeconds);
                collision.Resolve(world, PhysicsConstants.FixedPhysicsStepSeconds);
            }
        }
        Assert.AreEqual(GameDefaults.WalkSpeed, control.Player.Velocity.X, 0.1);
        Assert.AreEqual(GameDefaults.WalkSpeed * 2, boosted.Player.Velocity.X, 0.25);
        Assert.IsGreaterThan(control.Player.Velocity.X * 1.98, boosted.Player.Velocity.X);
    }

    [TestMethod]
    public async Task SpeedBoost_DoesNotChangeJetPackThrust()
    {
        var control = await World2D.LoadAsync(new DiskAssetFileProvider(), "Throwables");
        var boosted = await World2D.LoadAsync(new DiskAssetFileProvider(), "Throwables");
        var input = new InputState();
        input.KeyDown(input.Preset.Action1.Code);
        foreach (var world in new[] { control, boosted })
        {
            var pack = world.Objects.OfType<Collectable2D>().First(item => item.Type == CollectableType.Container && item.ContainerGearName == "JetPack");
            InteractionHandler.OnCollected(world, world.Player, pack);
            world.ApplyPendingRemovals();
            Assert.IsTrue(world.Player.TrySelectGear(world.Player.FindGear("JetPack")!));
            world.Player.Position = new Vector2D(15, 8);
            world.Player.Velocity = Vector2D.Zero;
        }
        boosted.Player.StartSpeedBoost(3);
        new PhysicsSystem().Step(control, input, 0.1);
        new PhysicsSystem().Step(boosted, input, 0.1);
        Assert.IsTrue(boosted.Player.IsEquipmentActive);
        Assert.AreEqual(control.Player.Velocity.Y, boosted.Player.Velocity.Y, 1e-9);
    }

    [TestMethod]
    [DataRow("Walk", GameDefaults.WalkSpeed)]
    [DataRow("Crawl", GameDefaults.CrawlSpeed)]
    [DataRow("Climb", GameDefaults.ClimbHorizontalSpeed)]
    [DataRow("Hang", GameDefaults.HangSpeed)]
    [DataRow("Clamber", GameDefaults.ClamberSpeed)]
    public async Task SpeedBoost_DoublesSustainedHorizontalMotorTargets(string mode, double speed)
    {
        var world = await LoadForestAsync();
        var player = world.Player;
        var support = world.Objects.First(body => body.MaterialName == "Earth");
        support.Friction = 10000;
        player.Friction = 10000;
        player.Velocity = Vector2D.Zero;
        player.Stance = mode is "Crawl" or "Clamber" ? "Crawl" : "Walk";
        if (mode == "Climb")
        {
            player.IsClimbing = true;
            player.IsTouchingClimbable = true;
            player.AddContact(ContactType.Climbable, support);
        }
        else if (mode is "Hang" or "Clamber")
        {
            player.IsHanging = true;
            player.IsTouchingHangable = true;
            player.AddContact(ContactType.Hangable, support);
        }
        else
        {
            player.AddContact(ContactType.SurfaceBottom, support);
        }
        player.StartSpeedBoost(3);
        var input = new InputState();
        input.KeyDown("ArrowRight");
        new PhysicsSystem().Step(world, input, 0);
        Assert.AreEqual(2 * speed * player.Mass * player.MotorForceMultiplier, player.MotorForce.X, 1e-7);
    }

    [TestMethod]
    public async Task SpeedBoost_AllowsDiagonalClimbSpeedThroughGripGate()
    {
        var world = await LoadForestAsync();
        var player = world.Player;
        var pipe = world.Objects.First(body => body.IsClimbable);
        world.Objects.RemoveAll(body => body != player && body != pipe);
        player.Position = new Vector2D(pipe.Position.X - 1, pipe.Position.Y + 3);
        player.Velocity = new Vector2D(16, -20);
        player.IsClimbing = true;
        player.StartSpeedBoost(3);
        var collision = new CollisionSystem();
        collision.Resolve(world, 0);
        Assert.IsTrue(player.IsTouchingClimbable);

        player.ClearPowerUps();
        collision.Resolve(world, 0);
        Assert.IsFalse(player.IsTouchingClimbable);
    }

    [TestMethod]
    public async Task SpeedBoost_DoublesVerticalClimbingMotorTarget()
    {
        var world = await LoadForestAsync();
        var player = world.Player;
        var support = world.Objects.First(body => body.MaterialName == "Earth");
        support.Friction = 10000;
        player.Friction = 10000;
        player.IsClimbing = true;
        player.IsTouchingClimbable = true;
        player.AddContact(ContactType.Climbable, support);
        player.StartSpeedBoost(3);
        var input = new InputState();
        input.KeyDown("ArrowUp");
        new PhysicsSystem().Step(world, input, 0);
        var expected = -2 * GameDefaults.ClimbVerticalSpeed * player.Mass * player.MotorForceMultiplier - player.Mass * world.Gravity;
        Assert.AreEqual(expected, player.MotorForce.Y, 1e-7);
    }

    [TestMethod]
    public async Task SpeedBoost_DoesNotChangeGroundJumpImpulse()
    {
        var world = await LoadForestAsync();
        var player = world.Player;
        var floor = world.Objects.First(body => body.MaterialName == "Earth");
        player.AddContact(ContactType.SurfaceBottom, floor);
        player.StartSpeedBoost(3);
        var input = new InputState();
        input.KeyDown("Space");
        new PhysicsSystem().Step(world, input, 0);
        Assert.AreEqual(-GameDefaults.GroundJumpSpeed, player.Velocity.Y, 1e-8);
    }
}

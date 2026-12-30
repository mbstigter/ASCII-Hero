using ASCII_Hero.Client.Game.Constants;
using ASCII_Hero.Client.Game.World;

namespace ASCII_Hero.Client.Game.Physics;

/// <summary>
/// Gameplay consequences of hazard contacts and collectable overlaps detected by
/// <see cref="CollisionSystem"/>: kills, damage, lives, score, rings, keys, checkpoints,
/// world-end and death transitions, plus their sounds and effects. <see cref="CollisionSystem"/>
/// keeps the detection (solver surface contacts for solid hazards, overlap for passable hazards
/// and collectables) and the hazard-contact rising-edge history; this class decides only what
/// each interaction does.
/// </summary>
public static class InteractionHandler
{
    /// <summary>
    /// A killable hazard's health ran out. With a persistent effect clip (<c>EffectPersists</c>) the same
    /// hazard stays where it is as harmless remains showing that clip (see <see cref="IKillableBody.Defeat"/>);
    /// otherwise it is queued for removal and its effect (if configured) plays once at its position.
    /// </summary>
    public static void OnHazardKilled(World2D world, Body2D hazard, IKillableBody killable)
    {
        if (killable.EffectPersists && hazard is IEffectTrigger { EffectClipName: { } remainsClipName })
        {
            killable.Defeat(remainsClipName);
        }
        else
        {
            SpawnEffectIfConfigured(hazard, world);
            world.QueueRemoval(hazard);
        }

        world.PlaySound(killable.KillSoundName);
    }

    /// <summary>
    /// A killer body landed on a killable hazard hard enough: the hazard loses the killer's
    /// <see cref="IKillerBody.StompDamage"/> (see <see cref="DamageHazard"/>). When the hazard
    /// survives, the killer bounces off it (<see cref="GameDefaults.StompBounceSpeed"/>) instead of
    /// staying on top of it.
    /// </summary>
    public static void OnHazardStomped(World2D world, IKillerBody killer, Body2D hazard, IKillableBody killable)
    {
        if (!DamageHazard(world, hazard, killable, killer.StompDamage))
        {
            killer.Velocity = new Vector2D(killer.Velocity.X, Math.Min(killer.Velocity.Y, -GameDefaults.StompBounceSpeed));
        }
    }

    /// <summary>
    /// A thrown object hit a killable hazard hard enough: the hazard loses the object's
    /// <see cref="ThrowableObject2D.Damage"/> (see <see cref="DamageHazard"/>), and a
    /// single-use object is used up. A reusable one keeps bouncing.
    /// </summary>
    public static void OnHazardStruck(World2D world, ThrowableObject2D thrown, Body2D hazard, IKillableBody killable)
    {
        DamageHazard(world, hazard, killable, thrown.Damage);
        if (!thrown.Reusable)
        {
            UseUp(world, thrown);
        }
    }

    /// <summary>
    /// Hurts a killable hazard the same way a hazard hurts the player (see <see cref="OnHazardHit"/>):
    /// nothing happens during its safe window; otherwise it loses <paramref name="damage"/>. If that
    /// empties its health it is killed (<see cref="OnHazardKilled"/>, permanently); if it survives, its
    /// hurt sound and effect play and its own safe window
    /// (<see cref="IHurtableBody.Recovery"/>) starts. Returns whether it was killed.
    /// </summary>
    public static bool DamageHazard(World2D world, Body2D hazard, IKillableBody killable, double damage)
    {
        if (killable.Recovery.IsActive || killable.Health <= 0)
        {
            return false;
        }

        killable.Health = Math.Max(0, killable.Health - damage);
        if (killable.Health <= 0)
        {
            OnHazardKilled(world, hazard, killable);
            return true;
        }

        killable.Recovery.Start();
        world.PlaySound(killable.HurtSoundName);
        if (killable.HurtEffectClipName is { } hurtClipName)
        {
            SpawnEffect(hazard, hurtClipName, world, follow: true);
        }

        return false;
    }

    /// <summary>
    /// A thrown object came to rest: a reusable one now lies loose, ready to be picked up again;
    /// a single-use one is used up.
    /// </summary>
    public static void OnThrowableCameToRest(World2D world, ThrowableObject2D thrown)
    {
        thrown.Land();
        if (!thrown.Reusable)
        {
            UseUp(world, thrown);
        }
    }

    /// <summary>
    /// A collector touched a loose throwable. The player takes it into the gear slot matching its
    /// <see cref="ThrowableObject2D.GearName"/>, playing its pickup sound; without such a slot (or for
    /// any other collector) it stays where it is, an ordinary loose object.
    /// </summary>
    public static void OnThrowableTouched(World2D world, IPhysicsBody collector, ThrowableObject2D throwable)
    {
        if (collector is not Player2D player || player.FindGear(throwable.GearName) is not { } gear)
        {
            return;
        }

        gear.Add(throwable);
        world.PlaySound(throwable.CollectSoundName);
        world.QueueRemoval(throwable);
    }

    /// <summary>A single-use throwable is used up: its effect (e.g. a splat) plays where it is and it leaves the world.</summary>
    private static void UseUp(World2D world, ThrowableObject2D thrown)
    {
        SpawnEffectIfConfigured(thrown, world);
        world.QueueRemoval(thrown);
    }

    /// <summary>
    /// First frame of a fresh, ordinary (non-killing) hazard contact: if the moving body is the
    /// player, the hazard's damage is deducted first, and the player's hurt effect only plays if it
    /// survived - a fatal hit shows just the died effect. A survived hit also starts a short safe
    /// window (<see cref="Player2D.Recovery"/>) in which hazards can't hurt it again.
    /// A player already out of health (e.g. touching a hazard during the death delay) gets no sound or effect. If the deduction brings health to
    /// exactly 0, a Death transition starts: it costs a life, and GameLoop respawns (or ends the
    /// game) once the death effect has played. Any other moving body is unaffected by touching a hazard.
    /// </summary>
    public static void OnHazardHit(World2D world, Body2D body, Body2D hazard)
    {
        if (body is Player2D player)
        {
            ApplyPlayerDamage(world, player, ((IHazardBody)hazard).Damage);
        }
    }

    /// <summary>
    /// The player landed hard (see <see cref="Player2D.FallDamageImpactSpeed"/>) and loses
    /// <see cref="Player2D.FallDamage"/>, which can cost a life just like a hazard hit.
    /// </summary>
    public static void OnHardLanding(World2D world, Player2D player)
    {
        if (player.FallDamage > 0)
        {
            ApplyPlayerDamage(world, player, player.FallDamage);
        }
    }

    /// <summary>
    /// Applies hazard or fall damage unless the player's recovery window or invincibility is active.
    /// A surviving hit starts recovery and plays the hurt sound/effect; a fatal hit plays death
    /// feedback instead.
    /// </summary>
    private static void ApplyPlayerDamage(World2D world, Player2D player, double damage)
    {
        if (player.Health <= 0 || player.Recovery.IsActive || player.IsInvincible)
        {
            return;
        }

        if (!DamagePlayer(world, player, damage))
        {
            player.Recovery.Start();
            if (player.HurtEffectClipName is { } hurtClipName)
            {
                SpawnEffect(player, hurtClipName, world);
            }
        }
    }

    /// <summary>
    /// Deducts damage and plays the player's hurt or kill sound. When health reaches zero, a Death
    /// transition starts and costs a life. Returns whether this hit killed the player, so callers
    /// skip the hurt effect.
    /// </summary>
    private static bool DamagePlayer(World2D world, Player2D player, double damage)
    {
        if (player.Health <= 0)
        {
            return false;
        }

        player.Health = Math.Max(0, player.Health - damage);
        if (player.Health > 0)
        {
            world.PlaySound(player.HurtSoundName);
            return false;
        }

        world.PlaySound(player.KillSoundName);
        player.Lives = Math.Max(0, player.Lives - 1);
        world.PendingTransition = PendingTransition.Death;
        if (player.DiedEffectClipName is { } diedEffectClipName)
        {
            SpawnEffect(player, diedEffectClipName, world);
        }

        return true;
    }

    /// <summary>
    /// Uses the selected healing item when the player is not already at full health. Selection alone
    /// never consumes it; a fresh action-key press is required.
    /// </summary>
    public static bool TryUseHealing(World2D world)
    {
        var player = world.Player;
        if (player.Health >= GameDefaults.PlayerFullHealth
            || player.SelectedGear is not { } gear
            || !gear.TryPeek(out var item)
            || item is not Collectable2D { Type: CollectableType.Container, Sprite.Healing: { } definition } healingItem)
        {
            return false;
        }

        var resource = healingItem.Resource ?? throw new InvalidOperationException("Healing item has no resource.");
        if (resource.Remaining <= 0)
        {
            return false;
        }
        var needed = GameDefaults.PlayerFullHealth - player.Health;
        var consumed = resource.Consume(Math.Min(resource.Remaining, needed / definition.HealthPerResource));
        var healing = Math.Min(needed, consumed * definition.HealthPerResource);
        world.DiscardDepletedResource(gear, healingItem);
        world.PlaySound(healingItem.UseSoundName);
        player.Health = Math.Min(GameDefaults.PlayerFullHealth, player.Health + healing);
        if (player.HealedEffectClipName is { } healedEffectClipName)
        {
            SpawnEffect(player, healedEffectClipName, world);
        }

        return true;
    }

    /// <summary>
    /// Handles a collector overlapping a collectable, including its pickup effect and any
    /// type-specific player effects or power-ups. The collector's generic EffectClipName is not
    /// triggered by an unrelated pickup.
    /// </summary>
    public static void OnCollected(World2D world, IPhysicsBody movingBody, Body2D collectable)
    {
        if (world.IsQueuedForRemoval(collectable))
        {
            return;
        }
        if (collectable is not Collectable2D typedCollectable)
        {
            world.PlaySound(collectable.CollectSoundName);
            SpawnEffectIfConfigured(collectable, world);
            world.QueueRemoval(collectable);
            return;
        }
        if (!typedCollectable.IsCollectable || typedCollectable.IsAwaitingSeparation)
        {
            return;
        }
        if (typedCollectable.Type is CollectableType.Invincibility or CollectableType.SpeedBoost or CollectableType.HighJump && movingBody is not Player2D)
        {
            return;
        }
        if (typedCollectable.Type == CollectableType.Container)
        {
            if (movingBody is not Player2D containerPlayer
                || containerPlayer.FindGear(typedCollectable.ContainerGearName ?? string.Empty) is not { } slot)
            {
                return;
            }
            if (slot.TryPeek(out var held)
                && (held is not Collectable2D { Resource.Remaining: <= 0 } previous
                    || previous.Type != typedCollectable.Type
                    || typedCollectable.Resource is not { Remaining: > 0 }))
            {
                return;
            }
        }
        if (typedCollectable.Type == CollectableType.Resource)
        {
            if (movingBody is not Player2D supplyPlayer || typedCollectable.SupplyType is not { } supplyType)
            {
                return;
            }
            foreach (var slot in supplyPlayer.Gear)
            {
                if (slot.TryFind(candidate => candidate is Collectable2D { Resource: { } r } c
                    && string.Equals(c.Sprite.Resource?.ResourceType, supplyType, StringComparison.OrdinalIgnoreCase)
                    && r.Remaining < r.Capacity, out var target)
                    && target is Collectable2D { Resource: { } resource })
                {
                    resource.Replenish(typedCollectable.SupplyAmount);
                    world.PlaySound(typedCollectable.CollectSoundName);
                    SpawnEffectIfConfigured(collectable, world, typedCollectable.EffectPersists);
                    world.QueueRemoval(collectable);
                    return;
                }
            }
            return;
        }
        if (typedCollectable.Type is not null)
        {
            world.PlaySound(typedCollectable.CollectSoundName);
        }

        // Every variant below is removed on pickup and spawns its own effect (if
        // configured), honoring EffectPersists so the effect can remain in the
        // collectable's place - so any collectable
        // variant can be turned into a permanent "used" marker via its placement's own
        // EffectPersists key, not just Checkpoint/WorldEnd.
        switch (typedCollectable.Type)
        {
            case CollectableType.Diamond:
                SpawnEffectIfConfigured(collectable, world, typedCollectable.EffectPersists);
                world.QueueRemoval(collectable);
                if (movingBody is Player2D diamondPlayer)
                {
                    diamondPlayer.Score += GameDefaults.DiamondScore;
                }
                break;

            case CollectableType.Ring:
                SpawnEffectIfConfigured(collectable, world, typedCollectable.EffectPersists);
                world.QueueRemoval(collectable);
                if (movingBody is Player2D ringPlayer)
                {
                    ringPlayer.Score += GameDefaults.RingScore;
                    ringPlayer.Rings++;
                    if (ringPlayer.Rings >= world.RingsPerLife)
                    {
                        ringPlayer.Rings = 0;
                        ringPlayer.Lives++;
                        world.PlaySound(ringPlayer.ExtraLifeSoundName);
                        if (ringPlayer.ExtraLifeEffectClipName is { } extraLifeEffectClipName)
                        {
                            SpawnEffect(ringPlayer, extraLifeEffectClipName, world, extraLifeReward: true);
                        }
                    }
                }
                break;

            case CollectableType.Invincibility:
            case CollectableType.SpeedBoost:
            case CollectableType.HighJump:
                if (movingBody is Player2D powerUpPlayer)
                {
                    switch (typedCollectable.Type)
                    {
                        case CollectableType.Invincibility:
                            powerUpPlayer.StartInvincibility(typedCollectable.PowerUpDurationSeconds);
                            break;
                        case CollectableType.SpeedBoost:
                            powerUpPlayer.StartSpeedBoost(typedCollectable.PowerUpDurationSeconds);
                            break;
                        case CollectableType.HighJump:
                            powerUpPlayer.StartHighJump(typedCollectable.PowerUpDurationSeconds);
                            break;
                    }
                    SpawnEffectIfConfigured(collectable, world, typedCollectable.EffectPersists);
                    world.QueueRemoval(collectable);
                }
                break;

            case CollectableType.Checkpoint:
                // Same as Diamond/Ring, but records the respawn point instead of
                // adjusting a player stat, and - if the collector is the player - also
                // plays the player's own checkpoint-reached effect clip (e.g. "checkpointreached")
                // as a second, independent effect.
                SpawnEffectIfConfigured(collectable, world, typedCollectable.EffectPersists);
                world.QueueRemoval(collectable);
                if (movingBody is Player2D checkpointPlayer)
                {
                    world.RespawnPoint = collectable.Position;
                    if (checkpointPlayer.CheckpointReachedEffectClipName is { } checkpointReachedEffectClipName)
                    {
                        SpawnEffect(checkpointPlayer, checkpointReachedEffectClipName, world);
                    }
                }
                break;

            case CollectableType.WorldEnd:
                // Same as Diamond/Ring, but starts a WorldEnd transition instead of
                // adjusting a player stat: GameLoop lets the player's world-end effect and
                // the sound play before completing the world.
                SpawnEffectIfConfigured(collectable, world, typedCollectable.EffectPersists);
                world.QueueRemoval(collectable);
                if (movingBody is Player2D worldEndPlayer)
                {
                    if (worldEndPlayer.WorldEndReachedEffectClipName is { } worldEndReachedEffectClipName)
                    {
                        SpawnEffect(worldEndPlayer, worldEndReachedEffectClipName, world);
                    }

                    world.PendingTransition = PendingTransition.WorldEnd;
                }
                break;

            case CollectableType.Key:
                // Only the player can carry a key, in its Key gear slot, and a key needs its Lock
                // name (see Key2D.LockName) - without any of these it is left in place, inert.
                if (collectable is not Key2D { LockName.Length: > 0 } key
                    || movingBody is not Player2D keyPlayer
                    || keyPlayer.FindGear(Key2D.GearName) is not { } keyGear)
                {
                    break;
                }

                keyGear.Add(key);
                SpawnEffectIfConfigured(collectable, world, typedCollectable.EffectPersists);
                world.QueueRemoval(collectable);
                break;

            case CollectableType.Container:
                if (movingBody is Player2D carryingPlayer
                    && carryingPlayer.FindGear(typedCollectable.ContainerGearName!) is { } containerGear)
                {
                    if (containerGear.TryTake(out var previous))
                    {
                        var emptyPack = (Collectable2D)previous;
                        emptyPack.Drop(typedCollectable.Position, typedCollectable.Velocity);
                        world.Objects.Add(emptyPack);
                    }
                    containerGear.Add(typedCollectable);
                    if (!ReferenceEquals(carryingPlayer.SelectedGear, containerGear) && typedCollectable.Sprite.LightSource is not null)
                    {
                        typedCollectable.SetLightOn(false);
                    }
                    carryingPlayer.UpdatePose();
                    SpawnEffectIfConfigured(collectable, world, typedCollectable.EffectPersists);
                    world.QueueRemoval(collectable);
                }
                break;

            case null:
                // This placement's Type key was omitted/unrecognized in {World}_objects.ini -
                // deliberately inert (no effect, not removed, no player state changed) so a
                // missing Type is visibly "broken" during testing rather than silently
                // behaving like some default variant.
                break;
        }
    }

    /// <summary>
    /// A collector body has started overlapping a portal: plays the player's portal sound and effect (if
    /// configured) and queues the move to the portal's target world. The portal itself stays where it is,
    /// ready for the next use.
    /// </summary>
    public static void OnPortalEntered(World2D world, Portal2D portal, IPhysicsBody? collector = null)
    {
        if (collector is Player2D player)
        {
            world.PlaySound(player.PortalEnteredSoundName);
            if (player.PortalEnteredEffectClipName is { } portalEnteredEffectClipName)
            {
                SpawnEffect(player, portalEnteredEffectClipName, world);
            }
        }

        world.PendingPortal = portal;
        world.PendingTransition = PendingTransition.EnterWorld;
    }

    /// <summary>
    /// The player has arrived in a world through a portal: plays the player's arrival sound and effect, and
    /// when there is an effect freezes play briefly (<see cref="PendingTransition.Arrive"/>) so it can show.
    /// </summary>
    public static void OnPortalArrived(World2D world, Player2D player)
    {
        world.PlaySound(player.PortalArrivedSoundName);
        if (player.PortalArrivedEffectClipName is { } portalArrivedEffectClipName)
        {
            SpawnEffect(player, portalArrivedEffectClipName, world);
            world.PendingTransition = PendingTransition.Arrive;
        }
    }

    /// <summary>
    /// Spawns a cosmetic <see cref="EffectInstance2D"/> at <paramref name="body"/>'s current
    /// position if it implements <see cref="IEffectTrigger"/> with a non-null clip name
    /// configured; no-ops otherwise. When <paramref name="persists"/> is set, the clip is instead
    /// placed as a permanent passable <see cref="StaticObject2D"/> (e.g. a checkpoint's used marker),
    /// which plays the clip like an effect would and then stays, drawn behind the player.
    /// </summary>
    private static void SpawnEffectIfConfigured(Body2D body, World2D world, bool persists = false)
    {
        if (body is IEffectTrigger { EffectClipName: { } clipName })
        {
            SpawnEffect(body, clipName, world, persists);
        }
    }

    /// <summary>
    /// Spawns a cosmetic <see cref="EffectInstance2D"/> playing <paramref name="clipName"/> (on
    /// <paramref name="body"/>'s own <see cref="Body2D.Sprite"/>) at <paramref name="body"/>'s
    /// current position - for an explicit, call-site-chosen clip rather than a body's own single
    /// configured <see cref="IEffectTrigger.EffectClipName"/>. Lets one body (e.g. the player)
    /// play different effects for different situations as independent, possibly-overlapping
    /// <see cref="EffectInstance2D"/> instances. A player's effects follow the player (at the
    /// clip's offset, applying its tint); so does any effect spawned with <paramref name="follow"/>
    /// (a hazard's hurt effect); every other effect stays where it was spawned.
    /// </summary>
    private static void SpawnEffect(Body2D body, string clipName, World2D world, bool persists = false, bool follow = false, bool extraLifeReward = false)
    {
        if (persists)
        {
            var clip = body.Sprite.GetClip(clipName);
            var marker = new StaticObject2D { IsPassable = true };
            marker.Spawn(body.Sprite, clipName, clip.Reverse ? clip.DefaultFrame : 0, body.Position);
            world.Objects.Add(marker);
            return;
        }

        var effect = new EffectInstance2D { IsExtraLifeReward = extraLifeReward };
        effect.Spawn(body.Sprite, clipName, body.Position, followTarget: follow ? body : body as Player2D);
        world.Objects.Add(effect);
    }
}

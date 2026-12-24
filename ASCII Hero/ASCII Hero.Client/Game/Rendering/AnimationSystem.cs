using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.World;

namespace ASCII_Hero.Client.Game.Rendering;

/// <summary>
/// Updates animation state for every body in the world that has multi-frame clips with animation
/// timing configured, and queues the player's animation-driven sounds (movement, jump, land).
/// Called once per frame from the game loop, after physics/collision but before rendering, so
/// animated frame changes are immediately visible.
/// </summary>
public class AnimationSystem
{
    private bool _wasAirborne;
    private bool _hasPreviousAirborneState;

    /// <summary>Forgets the previous airborne state, so a newly loaded world plays no stale jump/land sound.</summary>
    public void Reset()
    {
        _wasAirborne = false;
        _hasPreviousAirborneState = false;
    }

    /// <summary>
    /// Plays the sprite's "Jump" sound on an upward take-off or wall push-off and its
    /// "Land" sound when it touches down after being airborne (not after climbing/hanging/swimming),
    /// using the same [Sounds] section as the per-pose movement sounds.
    /// </summary>
    private void UpdateJumpAndLandSounds(World2D world, Player2D player)
    {
        var airborne = !player.IsGrounded && !player.IsClimbing && !player.IsHanging && !player.IsSwimming;
        var startedJump = player.WallJumpPending ||
            (_hasPreviousAirborneState && airborne && !_wasAirborne && player.Velocity.Y < 0);
        if (startedJump && player.Sprite.PoseSounds.TryGetValue("Jump", out var jumpSound))
        {
            world.PlaySound(jumpSound);
        }
        else if (_hasPreviousAirborneState && !airborne && _wasAirborne && player.IsGrounded
            && player.Sprite.PoseSounds.TryGetValue("Land", out var landSound))
        {
            world.PlaySound(landSound);
        }

        player.WallJumpPending = false;
        _wasAirborne = airborne;
        _hasPreviousAirborneState = true;
    }

    /// <summary>
    /// Advances animation timers for all bodies in the world, decorations included, and the
    /// parallax layer's animation and drift (see <see cref="ParallaxLayer.Advance"/>). Bodies without animation settings
    /// or with single-frame clips no-op internally (see <see cref="Body2D.AdvanceAnimation"/>).
    /// Also ticks the lifetime of any <see cref="EffectInstance2D"/>, queuing it for removal once
    /// its effect has finished playing. A following effect is
    /// moved onto its target and applies its current tint (see <see cref="Body2D.TintColor"/>).
    /// While a world end or death is pending (physics frozen), the player is shown standing still
    /// in its default pose's idle clip instead of continuing its last movement animation.
    /// </summary>
    public void Update(World2D world, double deltaSeconds)
    {
        var transitionPending = world.PendingTransition != PendingTransition.None;
        if (transitionPending && world.Player.Sprite?.DefaultPose is { } defaultPose)
        {
            world.Player.IsEquipmentActive = false;
            world.Player.SetPose(world.Player.Sprite, defaultPose, Facing.Idle);
        }

        foreach (var body in world.Objects)
        {
            body.TintColor = null;
        }

        if (world.Player.Sprite is not null && !transitionPending && world.Player.UpdateAttachedEquipment() is { } attachedEquipment)
        {
            attachedEquipment.AdvanceAnimation(deltaSeconds);
        }

        foreach (var decoration in world.Decorations)
        {
            decoration.AdvanceAnimation(deltaSeconds);
        }

        world.Parallax?.Advance(deltaSeconds);

        if (!transitionPending)
        {
            foreach (var timed in world.Objects.OfType<TwoStateObject2D>())
            {
                timed.Tick(deltaSeconds);
            }
        }

        foreach (var body in world.Objects)
        {
            var advanced = !(transitionPending && body is Player2D) && body.AdvanceAnimation(deltaSeconds);

            if (body is Player2D jumpPlayer)
            {
                UpdateJumpAndLandSounds(world, jumpPlayer);
            }

            // Movement sounds: each time the player's moving clip steps to its next frame, the
            // displayed pose's own sound (if the sprite's [Sounds] section names one) plays, so
            // the rhythm automatically follows the pose's animation speed. Idle clips stay silent.
            if (advanced
                && body is Player2D player
                && !player.ResolvedPose.Equals("Jump", StringComparison.OrdinalIgnoreCase)
                && !player.Clip.Name.EndsWith("_idle", StringComparison.OrdinalIgnoreCase)
                && player.Sprite.PoseSounds.TryGetValue(player.ResolvedPose, out var poseSound))
            {
                world.PlaySound(poseSound);
            }

            if (body is EffectInstance2D effect)
            {
                effect.Tick(deltaSeconds);
                effect.Follow();
                if (effect.FollowTarget is { } target && effect.Clip.TintColor is not null)
                {
                    target.TintColor = effect.CurrentTintColor;
                }

                if (effect.IsExpiredAndShouldBeRemoved)
                {
                    world.QueueRemoval(effect);
                }
            }
        }

        if (world.Player.Sprite is { } playerSprite)
        {
            if (world.Player.HighJumpRemainingSeconds > 0 && playerSprite.Clips.TryGetValue("highjump", out var highJumpClip))
            {
                world.Player.TintColor = highJumpClip.TintAt(world.Player.HighJumpElapsedSeconds);
            }
            if (world.Player.SpeedBoostRemainingSeconds > 0 && playerSprite.Clips.TryGetValue("speedboost", out var speedBoostClip))
            {
                world.Player.TintColor = speedBoostClip.TintAt(world.Player.SpeedBoostElapsedSeconds);
            }
            if (world.Player.IsInvincible && playerSprite.Clips.TryGetValue("invincibility", out var invincibilityClip))
            {
                world.Player.TintColor = invincibilityClip.TintAt(world.Player.InvincibilityElapsedSeconds);
            }
        }
    }
}

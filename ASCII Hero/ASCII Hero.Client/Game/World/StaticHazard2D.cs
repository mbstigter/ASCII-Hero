using ASCII_Hero.Client.Game.Constants;

namespace ASCII_Hero.Client.Game.World;

/// <summary>
/// A non-moving hazard (e.g. spikes) backed by a loaded sprite asset. Like
/// <see cref="StaticObject2D"/> it is immovable terrain, but it also damages the player (or any
/// moving body) on contact.
/// </summary>
public class StaticHazard2D : StaticObject2D, IHazardBody, IEffectTrigger, IKillableBody
{
    /// <summary>
    /// Optional clip name (on this instance's own <see cref="Body2D.Sprite"/>) to play as a
    /// cosmetic effect on contact (e.g. a "crumble" clip when killed). Null (the default) means
    /// no effect.
    /// </summary>
    public string? EffectClipName { get; set; }

    /// <summary>
    /// Whether this instance can be "killed" (removed from the world) by a qualifying contact
    /// (landed on top of). Defaults to false, so existing worlds that don't opt in are unaffected.
    /// </summary>
    public bool IsKillable { get; set; }

    /// <summary>Whether this instance's effect (if configured) stays behind as harmless remains after a kill contact.</summary>
    public bool EffectPersists { get; set; }

    /// <inheritdoc />
    public bool IsDefeated { get; private set; }

    /// <inheritdoc />
    public bool IsHarmful => !IsDefeated;

    /// <inheritdoc />
    public void Defeat(string remainsClipName)
    {
        IsDefeated = true;
        IsKillable = false;
        BecomeRemains(remainsClipName);
    }

    /// <inheritdoc />
    public double Damage { get; set; } = GameDefaults.DefaultHazardDamage;

    /// <inheritdoc />
    public string? KillSoundName { get; set; }

    /// <inheritdoc />
    public double KillImpactSpeed { get; set; } = GameDefaults.DefaultKillImpactSpeed;

    /// <inheritdoc />
    public double Health { get; set; } = GameDefaults.DefaultHazardHealth;

    /// <inheritdoc />
    public HitRecovery Recovery { get; } = new(GameDefaults.DefaultHazardRecoverySeconds);

    /// <inheritdoc />
    public string? HurtEffectClipName { get; set; }

    /// <inheritdoc />
    public string? HurtSoundName { get; set; }
}

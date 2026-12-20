using ASCII_Hero.Client.Game.Constants;

namespace ASCII_Hero.Client.Game.World;

/// <summary>
/// A hazard (e.g. a toxic leaf or a patrolling snake) that moves and collides exactly like a
/// <see cref="DynamicObject2D"/> - including its optional patrol and directional pose - and
/// damages the player (or any moving body) on contact. Only the hazard/killable/effect
/// capabilities are added here, mirroring <see cref="StaticHazard2D"/> and
/// <see cref="KinematicHazard2D"/>.
/// </summary>
public class DynamicHazard2D : DynamicObject2D, IHazardBody, IEffectTrigger, IKillableBody
{
    private bool _isChasing;
    private Vector2D _playerTarget;

    /// <summary>Whether this patrolling hazard pursues the player.</summary>
    public bool Attacker { get; set; }

    /// <summary>Player detection distance in character widths.</summary>
    public double AttackRange { get; set; } = GameDefaults.DefaultAttackRange;

    /// <summary>Distance from the player beyond which pursuit stops.</summary>
    public double RetreatRange { get; set; } = GameDefaults.DefaultAttackRange * GameDefaults.DefaultRetreatRangeMultiplier;

    /// <summary>Update pursuit before the patrol force is calculated.</summary>
    public void UpdatePursuit(Player2D? player)
    {
        if (!Attacker || !IsPatrolling || IsDefeated || player is null)
        {
            _isChasing = false;
            return;
        }

        var dx = player.Position.X + player.Size.X / 2 - Position.X - Size.X / 2;
        var dy = player.Position.Y + player.Size.Y / 2 - Position.Y - Size.Y / 2;
        var distance = Math.Sqrt(dx * dx + 4 * dy * dy);
        // Aim this body's centre at the top of the player's head; detection remains centre-to-centre.
        _playerTarget = new Vector2D(Position.X + dx, player.Position.Y - Size.Y / 2);
        _isChasing = _isChasing ? distance <= RetreatRange : distance <= AttackRange;
    }

    /// <inheritdoc />
    protected override (double? X, double? Y) GetPatrolTarget() =>
        _isChasing ? (_playerTarget.X, _playerTarget.Y) : (null, null);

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
        IsPatrolling = false;
        MoveIntentX = 0.0;
        BecomeRemains(remainsClipName);
    }

    /// <summary>Remains never change pose: they keep playing the clip they were defeated with.</summary>
    public override void UpdatePose()
    {
        if (!IsDefeated)
        {
            base.UpdatePose();
        }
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

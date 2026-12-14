using System;

/// <summary>
/// Engine-independent per-player numbers that cards change. Everything the
/// game needs is read through the computed properties, which apply safety
/// limits so stacking many cards can never produce broken values.
/// </summary>
public sealed class PlayerStats
{
    public const float BaseMaxHealth = 100f;
    public const float BaseBulletDamage = 25f;
    public const float BaseFireInterval = 0.35f;
    /// <summary>World units per second. v0.8 fired at 14; the bigger, slower maps want a slower shot.</summary>
    public const float BaseBulletSpeed = 11f;
    /// <summary>Bullet radius in world units. v0.8 used 0.11; the smaller scale of v0.9 needs a smaller bullet.</summary>
    public const float BaseBulletRadius = 0.07f;
    public const float MinBulletSpeed = 3f, MaxBulletSpeed = 24f;
    public const float MinBulletRadius = 0.035f, MaxBulletRadius = 0.4f;
    /// <summary>Safety limits for the magazine size, however many ammo cards are stacked.</summary>
    public const int MinAmmo = 1, MaxAmmoLimit = 99;
    /// <summary>Angle between neighbouring bullets when a shot fires several.</summary>
    public const float SpreadStepDegrees = 9f;

    // Raw multipliers (1 = unchanged). Cards add to or subtract from these.
    public float HealthMult = 1f;
    public float SizeMult = 1f;
    public float MoveSpeedMult = 1f;
    public float JumpMult = 1f;
    public float GravityMult = 1f;
    public float FireRateMult = 1f;
    public float BulletSpeedMult = 1f;
    public float BulletDamageMult = 1f;
    public float BulletSizeMult = 1f;

    // Raw counters.
    public int ExtraBullets;
    /// <summary>Added to <see cref="GameTuning.StartingAmmo"/>; ammo cards raise it.</summary>
    public int AmmoBonus;
    public int Bounces;
    public int Pierce;
    public int AirJumps;
    public float HomingDegreesPerSecond;
    public float Lifesteal;
    public float RegenPerSecond;
    public bool LastStand;

    public float MaxHealth => Math.Max(20f, BaseMaxHealth * HealthMult);
    public float SizeScale => Clamp(SizeMult, 0.5f, 2.2f);
    public float MoveSpeedFactor => Math.Max(0.35f, MoveSpeedMult);
    public float JumpFactor => Clamp(JumpMult, 0.6f, 2f);
    public float GravityFactor => Math.Max(0.3f, GravityMult);
    public float FireInterval => Math.Max(0.07f, BaseFireInterval / Math.Max(0.2f, FireRateMult));
    public float BulletSpeed => Clamp(BaseBulletSpeed * BulletSpeedMult, MinBulletSpeed, MaxBulletSpeed);
    public float BulletDamage => Math.Max(2f, BaseBulletDamage * BulletDamageMult);
    public float BulletRadius => Clamp(BaseBulletRadius * BulletSizeMult, MinBulletRadius, MaxBulletRadius);
    /// <summary>Rounds available at the start of every round. Each trigger pull spends one, however many bullets it fires.</summary>
    public int MaxAmmo => Math.Max(MinAmmo, Math.Min(MaxAmmoLimit, GameTuning.StartingAmmo + AmmoBonus));
    public int BulletsPerShot => 1 + Math.Max(0, ExtraBullets);
    public int BounceCount => Math.Max(0, Bounces);
    public int PierceCount => Math.Max(0, Pierce);
    public int AirJumpCount => Math.Max(0, AirJumps);
    public float HomingTurnRate => Math.Max(0f, HomingDegreesPerSecond);
    public float LifestealFraction => Clamp(Lifesteal, 0f, 1f);
    public float Regen => Math.Max(0f, RegenPerSecond);

    private static float Clamp(float v, float lo, float hi) => v < lo ? lo : (v > hi ? hi : v);
}

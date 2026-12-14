/// <summary>
/// Engine-independent numbers that decide the game's scale and pace, kept in one place so the
/// maps, the player and the logic tests all agree. (Before v0.9 the player was scaled 0.7 and the
/// movement numbers were stored on the scene's Player object; the scene's copies are now ignored.)
/// </summary>
public static class GameTuning
{
    // ---------------------------------------------------------------- scale

    /// <summary>Scale of a player at size 1. v0.8 used 0.7; smaller players leave room for bigger maps.</summary>
    public const float PlayerScale = 0.42f;

    // ---------------------------------------------------------------- pace

    /// <summary>Horizontal run speed in world units per second at 100% move speed. v0.8: 4.5.</summary>
    public const float MoveSpeed = 2.5f;
    /// <summary>Launch speed of a jump at 100% jump power. v0.8: 8.5.</summary>
    public const float JumpSpeed = 7.2f;
    /// <summary>Rigidbody2D gravity scale at 100% gravity. v0.8: 2.3 (a slightly floatier, slower fall).</summary>
    public const float GravityScale = 1.9f;
    /// <summary>Project Settings > Physics 2D > Gravity Y (absolute value).</summary>
    public const float WorldGravity = 9.81f;
    /// <summary>Project Settings > Time > Fixed Timestep.</summary>
    public const float FixedDeltaTime = 0.02f;

    // ---------------------------------------------------------------- ammo

    /// <summary>Rounds in a full magazine at the start of every round. Cards can add more.</summary>
    public const int StartingAmmo = 15;
    /// <summary>When nobody alive has ammo left (and no bullet is still flying) the round ends after this many seconds.</summary>
    public const float OutOfAmmoSeconds = 3f;

    // ---------------------------------------------------------------- arena

    /// <summary>Fraction of the screen height at the top that the HUD covers; the map is framed below it.</summary>
    public const float HudReserveFraction = 0.15f;
    /// <summary>A player who gets this far outside the map's view (sideways or below) has fallen out and is eliminated.</summary>
    public const float KillMargin = 2.5f;
    /// <summary>Bullets keep flying this far outside the map's view before they are removed.</summary>
    public const float BulletMargin = 4f;
}

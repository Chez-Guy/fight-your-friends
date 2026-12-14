using UnityEngine;

/// <summary>
/// Fires bullets from the end of this player's gun along its aim direction.
/// Hold the Shoot action (left mouse button / J, or right trigger / right bumper) for automatic fire.
/// Fire rate, bullet count and bullet properties come from the player's card stats.
/// Ammo is finite: every trigger pull spends one round (however many bullets it fires) and a full
/// magazine is restored at the start of each round. With no ammo left the gun does nothing.
/// </summary>
[RequireComponent(typeof(PlayerController))]
public class GunShooter : MonoBehaviour
{
    private PlayerController player;
    private float cooldown;
    // A click that started in a menu must not fire when play resumes.
    private bool armed;

    private void Awake() { player = GetComponent<PlayerController>(); }

    private void Update()
    {
        if (SurvivalGame.Instance == null || !SurvivalGame.Instance.IsPlaying || Time.timeScale <= 0f)
        {
            armed = false;
            return;
        }
        cooldown -= Time.deltaTime;
        if (!player.ShootHeld) { armed = true; return; }
        if (!armed || cooldown > 0f || player.Ammo <= 0) return;
        if (Fire()) cooldown = player.Stats.FireInterval;
    }

    private bool Fire()
    {
        Transform arm = player.Arm;
        if (arm == null) return false;
        Vector2 direction = arm.right;
        Transform gun = arm.Find("Gun");
        if (gun == null && arm.childCount > 0) gun = arm.GetChild(0);
        Vector2 origin;
        if (gun != null)
        {
            // Start at the tip of the gun sprite (half its width along the aim direction).
            float halfLength = 0.25f;
            SpriteRenderer art = gun.GetComponent<SpriteRenderer>();
            if (art != null && art.sprite != null)
                halfLength = art.sprite.bounds.extents.x * Mathf.Abs(gun.lossyScale.x);
            origin = (Vector2)gun.position + direction * halfLength;
        }
        else origin = (Vector2)arm.position + direction * 0.5f;

        // The round is spent as soon as the trigger is pulled, even if the shot is then absorbed below.
        if (!player.TrySpendAmmo()) return false;

        // The gun can poke into a platform when the player stands against it. Never fire from inside
        // (or from the far side of) scenery: if something solid is between the body and the muzzle,
        // the shot is absorbed.
        if (MuzzleBlocked(origin)) return true;

        PlayerStats stats = player.Stats;
        int count = stats.BulletsPerShot;
        for (int i = 0; i < count; i++)
        {
            // Fan the bullets out evenly around the aim direction.
            float angle = (i - (count - 1) * 0.5f) * PlayerStats.SpreadStepDegrees;
            Vector2 bulletDirection = (Vector2)(Quaternion.Euler(0f, 0f, angle) * (Vector3)direction);
            Bullet.Spawn(player, origin, bulletDirection, stats);
        }
        return true;
    }

    private bool MuzzleBlocked(Vector2 muzzle)
    {
        RaycastHit2D[] hits = Physics2D.LinecastAll(player.transform.position, muzzle);
        foreach (RaycastHit2D hit in hits)
        {
            Collider2D collider = hit.collider;
            if (collider == null || collider.isTrigger) continue;
            if (collider.GetComponent<PlayerController>() != null) continue;
            if (collider.GetComponent<HazardMovement>() != null) continue;
            return true;
        }
        return false;
    }
}

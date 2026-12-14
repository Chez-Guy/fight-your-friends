using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A projectile fired by a player: a glowing bolt with a fading tail that points where it is flying.
/// It damages the first enemy player it touches (or passes through several with Piercer), destroys
/// hazards, and stops at (or, with Ricochet, bounces off) the ground and platforms. It can also curve
/// toward enemies. The maps have no side walls, so a bullet that misses simply flies out of the map.
/// </summary>
public class Bullet : MonoBehaviour
{
    private const float BaseLifetime = 2f;
    private const float LifetimePerBounce = 2f;
    // Keeps a bouncing bullet just off the surface it hit so it does not hit it again at once.
    private const float SkinWidth = 0.02f;
    // Bolt art: 64x16 pixels at 16 pixels per unit, the bright head centred 52 pixels from the left.
    // The head is exactly 1 unit wide, so scaling the bullet by its diameter makes the head match its hit circle.
    private const int BoltWidth = 64, BoltHeight = 16, BoltHeadX = 52;
    private const float BoltPixelsPerUnit = 16f;
    private static Sprite dotSprite;
    private static Sprite boltSprite;
    private static int activeCount;

    /// <summary>How many bullets are currently flying (used to detect a round that has run out of ammo).</summary>
    public static int ActiveCount => activeCount;

    private PlayerController owner;
    private Vector2 velocity;
    private float radius;
    private float damage;
    private int bouncesLeft;
    private int pierceLeft;
    private float homingDegreesPerSecond;
    private float lifetime;
    private float age;
    private Color tint = Color.white;
    private readonly List<Component> alreadyHit = new List<Component>();

    public static void Spawn(PlayerController owner, Vector2 position, Vector2 direction, PlayerStats stats)
    {
        if (direction.sqrMagnitude < 0.0001f) return;
        direction.Normalize();
        float radius = stats.BulletRadius;
        Color tint = owner != null ? Color.Lerp(Color.white, owner.PlayerColor, 0.75f) : new Color(1f, 0.92f, 0.3f, 1f);

        GameObject bullet = new GameObject("Bullet");
        bullet.transform.position = new Vector3(position.x, position.y, 0f);
        bullet.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
        bullet.transform.localScale = Vector3.one * (radius * 2f);
        SpriteRenderer art = bullet.AddComponent<SpriteRenderer>();
        art.sprite = BoltSprite();
        art.color = tint;
        art.sortingOrder = 4;

        // A white-hot core on top of the coloured glow.
        GameObject core = new GameObject("Core");
        core.transform.SetParent(bullet.transform, false);
        core.transform.localScale = Vector3.one * 0.5f;
        SpriteRenderer coreArt = core.AddComponent<SpriteRenderer>();
        coreArt.sprite = DotSprite();
        coreArt.color = Color.white;
        coreArt.sortingOrder = 5;

        Bullet component = bullet.AddComponent<Bullet>();
        component.owner = owner;
        component.velocity = direction * stats.BulletSpeed;
        component.radius = radius;
        component.damage = stats.BulletDamage;
        component.bouncesLeft = stats.BounceCount;
        component.pierceLeft = stats.PierceCount;
        component.homingDegreesPerSecond = stats.HomingTurnRate;
        component.lifetime = BaseLifetime + LifetimePerBounce * stats.BounceCount;
        component.tint = tint;
    }

    // Generated at runtime so bullets do not depend on any art assets.
    private static Sprite DotSprite()
    {
        if (dotSprite != null) return dotSprite;
        const int size = 32;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.filterMode = FilterMode.Bilinear;
        float center = (size - 1) / 2f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float distance = Mathf.Sqrt((x - center) * (x - center) + (y - center) * (y - center));
                texture.SetPixel(x, y, new Color(1f, 1f, 1f, distance <= size / 2f - 1f ? 1f : 0f));
            }
        texture.Apply();
        // 32 pixels per unit: the sprite is exactly 1 world unit wide before scaling.
        dotSprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        return dotSprite;
    }

    // A comet: a round head on the right and a tapering tail that fades out to the left.
    private static Sprite BoltSprite()
    {
        if (boltSprite != null) return boltSprite;
        Texture2D texture = new Texture2D(BoltWidth, BoltHeight, TextureFormat.RGBA32, false);
        texture.filterMode = FilterMode.Bilinear;
        texture.wrapMode = TextureWrapMode.Clamp;
        float centerY = (BoltHeight - 1) / 2f;
        float headRadius = BoltHeight / 2f;
        for (int y = 0; y < BoltHeight; y++)
            for (int x = 0; x < BoltWidth; x++)
            {
                float dx = x - BoltHeadX;
                float dy = y - centerY;
                // Head: a disc with a soft one-pixel edge.
                float head = Mathf.Clamp01(headRadius - Mathf.Sqrt(dx * dx + dy * dy));
                // Tail: brighter and wider near the head, thin and faint at the far end.
                float tail = 0f;
                if (x <= BoltHeadX)
                {
                    float along = x / (float)BoltHeadX;
                    float halfWidth = headRadius * (0.12f + 0.88f * along);
                    float across = Mathf.Clamp01(1f - Mathf.Abs(dy) / halfWidth);
                    tail = Mathf.Pow(along, 1.6f) * across * 0.85f;
                }
                texture.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Max(head, tail)));
            }
        texture.Apply();
        boltSprite = Sprite.Create(texture, new Rect(0, 0, BoltWidth, BoltHeight),
            new Vector2(BoltHeadX / (float)BoltWidth, 0.5f), BoltPixelsPerUnit);
        return boltSprite;
    }

    private void OnEnable() { activeCount++; }
    private void OnDisable() { activeCount = Mathf.Max(0, activeCount - 1); }

    /// <summary>A short flash where a bullet hit something.</summary>
    private void Spark(Vector2 point)
    {
        HitPop.Spawn(DotSprite(), new Vector3(point.x, point.y, 0f), Vector3.one * (radius * 3f), tint);
    }

    private void Update()
    {
        if (SurvivalGame.Instance == null || !SurvivalGame.Instance.IsPlaying) return;
        float dt = Time.deltaTime;
        if (homingDegreesPerSecond > 0f) Steer(dt);

        float speed = velocity.magnitude;
        float step = speed * dt;
        if (step > 0f)
        {
            // Sweep the whole distance so fast bullets cannot skip over a target or a wall.
            Vector2 start = transform.position;
            Vector2 direction = velocity / speed;
            RaycastHit2D[] hits = Physics2D.CircleCastAll(start, radius, direction, step);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            bool bounced = false;
            foreach (RaycastHit2D hit in hits)
            {
                Collider2D collider = hit.collider;
                if (collider == null) continue;
                PlayerController victim = collider.GetComponent<PlayerController>();
                if (victim != null)
                {
                    if (victim == owner || !victim.IsAlive || alreadyHit.Contains(victim)) continue;
                    alreadyHit.Add(victim);
                    victim.TakeDamage(damage, owner);
                    Spark(hit.point);
                    if (ConsumePierce()) return;
                    continue;
                }
                HazardMovement hazard = collider.GetComponent<HazardMovement>();
                if (hazard != null)
                {
                    if (alreadyHit.Contains(hazard)) continue;
                    alreadyHit.Add(hazard);
                    hazard.Shoot();
                    if (ConsumePierce()) return;
                    continue;
                }
                if (collider.isTrigger) continue;

                // Solid scenery (ground, platforms, walls). Hits are sorted by distance, so anything
                // behind this collider is never reached: bullets cannot shoot through scenery,
                // not even with Piercer (which only passes through players).
                if (bouncesLeft > 0)
                {
                    bouncesLeft--;
                    velocity = Vector2.Reflect(velocity, hit.normal);
                    transform.position = hit.centroid + hit.normal * SkinWidth;
                    Spark(hit.point);
                    bounced = true;
                    break;
                }
                Spark(hit.point);
                Destroy(gameObject);
                return;
            }
            if (!bounced) transform.position = start + velocity * dt;
        }

        // Point the bolt along its (possibly bounced or curved) flight direction.
        if (velocity.sqrMagnitude > 0.0001f)
            transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(velocity.y, velocity.x) * Mathf.Rad2Deg);

        age += dt;
        if (age > lifetime || LeftTheMap(transform.position)) Destroy(gameObject);
    }

    // There are no side walls: a bullet is only removed once it is well outside the map the camera shows.
    private static bool LeftTheMap(Vector3 position)
    {
        ArenaView arena = ArenaView.Current;
        if (arena != null && arena.Map != null) return arena.IsBulletGone(position);
        return Mathf.Abs(position.x) > 20f || position.y < -12f || position.y > 20f;
    }

    /// <summary>Uses up one pierce, or destroys the bullet if none are left. Returns true if destroyed.</summary>
    private bool ConsumePierce()
    {
        if (pierceLeft > 0) { pierceLeft--; return false; }
        Destroy(gameObject);
        return true;
    }

    // Heat Seeker: turn gently toward the nearest living enemy.
    private void Steer(float dt)
    {
        if (SurvivalGame.Instance == null) return;
        PlayerController nearest = null;
        float best = float.MaxValue;
        foreach (PlayerController candidate in SurvivalGame.Instance.Players)
        {
            if (candidate == null || candidate == owner || !candidate.IsAlive) continue;
            float distance = ((Vector2)candidate.transform.position - (Vector2)transform.position).sqrMagnitude;
            if (distance < best) { best = distance; nearest = candidate; }
        }
        if (nearest == null) return;
        Vector2 wanted = (Vector2)nearest.transform.position - (Vector2)transform.position;
        if (wanted.sqrMagnitude < 0.0001f) return;
        float angle = Vector2.SignedAngle(velocity, wanted);
        float maxTurn = homingDegreesPerSecond * dt;
        float turn = Mathf.Clamp(angle, -maxTurn, maxTurn);
        velocity = (Vector2)(Quaternion.Euler(0f, 0f, turn) * (Vector3)velocity);
    }
}

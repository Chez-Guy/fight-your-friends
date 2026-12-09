using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A projectile fired by a player. It damages the first enemy player it touches (or passes through
/// several with Piercer), destroys hazards, and stops at (or, with Ricochet, bounces off) the ground,
/// platforms and walls. It can also curve toward enemies.
/// </summary>
public class Bullet : MonoBehaviour
{
    private const float BaseLifetime = 1.5f;
    private const float LifetimePerBounce = 1.5f;
    // Slightly larger than the visible arena so bullets leave the screen before vanishing.
    private const float MaxX = 5.3f, MinY = -1f, MaxY = 4.5f;
    // Walls used by the Ricochet card.
    private const float WallX = 3.8f, FloorY = 0f, CeilingY = 3.5f;
    // Keeps a bouncing bullet just off the surface it hit so it does not hit it again at once.
    private const float SkinWidth = 0.02f;
    private static Sprite dotSprite;

    private PlayerController owner;
    private Vector2 velocity;
    private float radius;
    private float damage;
    private int bouncesLeft;
    private int pierceLeft;
    private float homingDegreesPerSecond;
    private float lifetime;
    private float age;
    private readonly List<Component> alreadyHit = new List<Component>();

    public static void Spawn(PlayerController owner, Vector2 position, Vector2 direction, PlayerStats stats)
    {
        if (direction.sqrMagnitude < 0.0001f) return;
        direction.Normalize();
        float radius = stats.BulletRadius;
        GameObject bullet = new GameObject("Bullet");
        bullet.transform.position = new Vector3(position.x, position.y, 0f);
        bullet.transform.localScale = Vector3.one * (radius * 2f);
        SpriteRenderer art = bullet.AddComponent<SpriteRenderer>();
        art.sprite = DotSprite();
        art.color = owner != null ? Color.Lerp(Color.white, owner.PlayerColor, 0.75f) : new Color(1f, 0.92f, 0.3f, 1f);
        art.sortingOrder = 4;
        Bullet component = bullet.AddComponent<Bullet>();
        component.owner = owner;
        component.velocity = direction * stats.BulletSpeed;
        component.radius = radius;
        component.damage = stats.BulletDamage;
        component.bouncesLeft = stats.BounceCount;
        component.pierceLeft = stats.PierceCount;
        component.homingDegreesPerSecond = stats.HomingTurnRate;
        component.lifetime = BaseLifetime + LifetimePerBounce * stats.BounceCount;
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
                    bounced = true;
                    break;
                }
                Destroy(gameObject);
                return;
            }
            if (!bounced) transform.position = start + velocity * dt;
        }

        if (bouncesLeft > 0) BounceOffWalls();

        age += dt;
        Vector3 position = transform.position;
        if (age > lifetime || Mathf.Abs(position.x) > MaxX || position.y < MinY || position.y > MaxY)
            Destroy(gameObject);
    }

    /// <summary>Uses up one pierce, or destroys the bullet if none are left. Returns true if destroyed.</summary>
    private bool ConsumePierce()
    {
        if (pierceLeft > 0) { pierceLeft--; return false; }
        Destroy(gameObject);
        return true;
    }

    private void BounceOffWalls()
    {
        Vector3 p = transform.position;
        bool bounced = false;
        if ((p.x < -WallX && velocity.x < 0f) || (p.x > WallX && velocity.x > 0f))
        {
            velocity.x = -velocity.x;
            p.x = Mathf.Clamp(p.x, -WallX, WallX);
            bounced = true;
        }
        if ((p.y < FloorY && velocity.y < 0f) || (p.y > CeilingY && velocity.y > 0f))
        {
            velocity.y = -velocity.y;
            p.y = Mathf.Clamp(p.y, FloorY, CeilingY);
            bounced = true;
        }
        if (bounced)
        {
            bouncesLeft--;
            transform.position = p;
        }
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

using UnityEngine;

/// <summary>Moves a trigger hazard across the arena and destroys it after a hit or exit.</summary>
[RequireComponent(typeof(Rigidbody2D), typeof(CircleCollider2D))]
public class HazardMovement : MonoBehaviour
{
    private Rigidbody2D body;
    private float speed;
    public void Initialize(float horizontalSpeed) { speed = horizontalSpeed; }
    private void Awake() { body = GetComponent<Rigidbody2D>(); }
    private void FixedUpdate()
    {
        if (SurvivalGame.Instance == null || !SurvivalGame.Instance.IsPlaying) return;
        body.MovePosition(body.position + Vector2.right * (speed * Time.fixedDeltaTime));
        if ((speed > 0 && body.position.x > 4.6f) || (speed < 0 && body.position.x < -4.6f)) Destroy(gameObject);
    }
    /// <summary>Called when a player's bullet hits this hazard.</summary>
    public void Shoot()
    {
        SpriteRenderer art = GetComponent<SpriteRenderer>();
        if (art != null) HitPop.Spawn(art.sprite, transform.position, transform.localScale);
        Destroy(gameObject);
    }
    private void OnTriggerEnter2D(Collider2D other)
    {
        PlayerController player = other.GetComponent<PlayerController>();
        if (player == null || !player.IsAlive) return;
        player.TakeDamage(SurvivalGame.HazardDamage, null);
        Destroy(gameObject);
    }
}

using UnityEngine;

/// <summary>Short expanding, fading flash left behind when a hazard is shot, a player is hit or a bullet strikes a surface.</summary>
public class HitPop : MonoBehaviour
{
    private const float Duration = 0.2f;
    private SpriteRenderer art;
    private Vector3 startScale;
    private Color startColor;
    private float age;

    public static void Spawn(Sprite sprite, Vector3 position, Vector3 scale)
    {
        Spawn(sprite, position, scale, new Color(1f, 0.75f, 0.2f, 1f));
    }

    /// <summary>Same flash in a chosen colour (used for bullet impacts).</summary>
    public static void Spawn(Sprite sprite, Vector3 position, Vector3 scale, Color color)
    {
        if (sprite == null) return;
        GameObject pop = new GameObject("Hazard Pop");
        pop.transform.position = position;
        pop.transform.localScale = scale;
        SpriteRenderer renderer = pop.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.color = color;
        renderer.sortingOrder = 5;
        pop.AddComponent<HitPop>();
    }

    private void Awake()
    {
        art = GetComponent<SpriteRenderer>();
        startScale = transform.localScale;
        startColor = art.color;
    }

    private void Update()
    {
        // Unscaled time so a pause for the upgrade menu cannot freeze the flash on screen.
        age += Time.unscaledDeltaTime;
        float t = Mathf.Clamp01(age / Duration);
        transform.localScale = startScale * (1f + 0.8f * t);
        art.color = new Color(startColor.r, startColor.g, startColor.b, 1f - t);
        if (t >= 1f) Destroy(gameObject);
    }
}

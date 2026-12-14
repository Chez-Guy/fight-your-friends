using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Builds the current <see cref="ArenaMap"/> in the scene at runtime: one solid block per platform on
/// the Ground layer, plus the camera background colour. The scene's original hand-placed platforms
/// (the "Surfaces" object) are switched off, and their sprite is reused so the maps keep the same look.
/// There are no side walls or ceiling: <see cref="IsFallenOut"/> tells the players when they have left the map.
/// </summary>
public class ArenaView : MonoBehaviour
{
    public static ArenaView Current { get; private set; }

    private const string LegacySurfacesName = "Surfaces";
    private const int FallbackGroundLayer = 6;

    private readonly List<GameObject> blocks = new List<GameObject>();
    private ArenaMap map;
    private Sprite blockSprite;
    private Material blockMaterial;
    private Color blockColor = Color.white;
    private int blockSortingOrder;
    private int groundLayer = FallbackGroundLayer;

    /// <summary>The map that is currently built, or null before the first <see cref="Show"/>.</summary>
    public ArenaMap Map => map;

    public static ArenaView Create()
    {
        GameObject host = new GameObject("Arena");
        return host.AddComponent<ArenaView>();
    }

    private void Awake()
    {
        Current = this;
        int layer = LayerMask.NameToLayer("Ground");
        groundLayer = layer >= 0 ? layer : FallbackGroundLayer;
        TakeOverLegacySurfaces();
    }

    private void OnDestroy()
    {
        if (Current == this) Current = null;
    }

    /// <summary>Reuses the look of the scene's original platforms, then switches them off.</summary>
    private void TakeOverLegacySurfaces()
    {
        GameObject surfaces = GameObject.Find(LegacySurfacesName);
        if (surfaces != null)
        {
            SpriteRenderer source = surfaces.GetComponentInChildren<SpriteRenderer>(true);
            if (source != null && source.sprite != null)
            {
                blockSprite = source.sprite;
                blockMaterial = source.sharedMaterial;
                blockColor = source.color;
                blockSortingOrder = source.sortingOrder;
            }
            surfaces.SetActive(false);
        }
        if (blockSprite == null) blockSprite = CreateFallbackSprite();
    }

    // Only used if the scene's platform art cannot be found: a plain dark square.
    private Sprite CreateFallbackSprite()
    {
        Texture2D texture = new Texture2D(4, 4, TextureFormat.RGBA32, false);
        Color32[] pixels = new Color32[16];
        for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(255, 255, 255, 255);
        texture.SetPixels32(pixels);
        texture.Apply();
        blockColor = new Color(0.05f, 0.05f, 0.05f, 1f);
        return Sprite.Create(texture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
    }

    /// <summary>Replaces the platforms with those of <paramref name="newMap"/> and tints the background.</summary>
    public void Show(ArenaMap newMap)
    {
        if (newMap == null) return;
        Clear();
        map = newMap;
        foreach (PlatformRect rect in map.Platforms) Build(rect);

        Camera cam = Camera.main;
        if (cam != null) cam.backgroundColor = new Color(map.BackgroundR, map.BackgroundG, map.BackgroundB, 1f);
        // New colliders must be known to the physics engine before anyone is placed on them.
        Physics2D.SyncTransforms();
    }

    private void Clear()
    {
        foreach (GameObject block in blocks)
        {
            if (block == null) continue;
            // Switch off first: Destroy only happens at the end of the frame, and the old colliders must go now.
            block.SetActive(false);
            Destroy(block);
        }
        blocks.Clear();
    }

    private void Build(PlatformRect rect)
    {
        Vector2 size = blockSprite.bounds.size;
        GameObject block = new GameObject("Platform");
        block.layer = groundLayer;
        block.transform.SetParent(transform, false);
        block.transform.position = new Vector3(rect.CenterX, rect.CenterY, 0f);
        block.transform.localScale = new Vector3(rect.Width / size.x, rect.Height / size.y, 1f);

        SpriteRenderer art = block.AddComponent<SpriteRenderer>();
        art.sprite = blockSprite;
        art.color = blockColor;
        art.sortingOrder = blockSortingOrder;
        if (blockMaterial != null) art.sharedMaterial = blockMaterial;

        BoxCollider2D collider = block.AddComponent<BoxCollider2D>();
        collider.size = size;
        blocks.Add(block);
    }

    // ---------------------------------------------------------------- queries

    /// <summary>Where a player's feet start (the top of the platform they stand on).</summary>
    public Vector2 SpawnFor(int index, int count)
    {
        if (map == null) return Vector2.zero;
        SpawnPoint spawn = map.SpawnFor(index, count);
        return new Vector2(spawn.X, spawn.Y);
    }

    /// <summary>True if a player at this position has fallen out of the map.</summary>
    public bool IsFallenOut(Vector2 position) => map != null && map.IsFallenOut(position.x, position.y);

    /// <summary>True if a bullet at this position has left the map for good.</summary>
    public bool IsBulletGone(Vector2 position) => map != null && map.IsBulletGone(position.x, position.y);
}

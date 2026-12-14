using System;
using System.Collections.Generic;

/// <summary>An axis-aligned solid block (world units). Players stand on its top edge.</summary>
public readonly struct PlatformRect
{
    public readonly float Left, Right, Top, Bottom;
    public PlatformRect(float left, float right, float top, float bottom)
    {
        Left = left; Right = right; Top = top; Bottom = bottom;
    }
    public float Width => Right - Left;
    public float Height => Top - Bottom;
    public float CenterX => (Left + Right) * 0.5f;
    public float CenterY => (Top + Bottom) * 0.5f;
}

/// <summary>A point a player's feet start on (Y is the top of the platform they stand on).</summary>
public readonly struct SpawnPoint
{
    public readonly float X, Y;
    public SpawnPoint(float x, float y) { X = x; Y = y; }
}

/// <summary>
/// Engine-independent description of one arena. The maps have no side walls or ceiling: the
/// camera frames <see cref="MinX"/>..<see cref="MaxX"/> by <see cref="MinY"/>..<see cref="MaxY"/>,
/// and anyone who leaves that frame by more than <see cref="GameTuning.KillMargin"/> has fallen out.
/// </summary>
public sealed class ArenaMap
{
    public const int SpawnLeft = 0, SpawnRight = 1, SpawnCenter = 2, SpawnCenterLeft = 3, SpawnCenterRight = 4;

    public readonly string Name;
    /// <summary>The part of the world the camera keeps in view.</summary>
    public readonly float MinX, MaxX, MinY, MaxY;
    public readonly PlatformRect[] Platforms;
    /// <summary>Five start points: left, right, center, center-left, center-right (see the Spawn* constants).</summary>
    public readonly SpawnPoint[] Spawns;
    /// <summary>Camera background colour (red, green, blue 0..1).</summary>
    public readonly float BackgroundR, BackgroundG, BackgroundB;

    public ArenaMap(string name, float minX, float maxX, float minY, float maxY,
        PlatformRect[] platforms, SpawnPoint[] spawns, float r, float g, float b)
    {
        if (spawns == null || spawns.Length != 5) throw new ArgumentException("an arena needs exactly five spawn points", nameof(spawns));
        Name = name;
        MinX = minX; MaxX = maxX; MinY = minY; MaxY = maxY;
        Platforms = platforms;
        Spawns = spawns;
        BackgroundR = r; BackgroundG = g; BackgroundB = b;
    }

    public float Width => MaxX - MinX;
    public float Height => MaxY - MinY;
    public float CenterX => (MinX + MaxX) * 0.5f;
    public float CenterY => (MinY + MaxY) * 0.5f;

    /// <summary>Start point of player <paramref name="index"/> (0-based) in a match with <paramref name="count"/> players.</summary>
    public SpawnPoint SpawnFor(int index, int count)
    {
        int[] two = { SpawnLeft, SpawnRight };
        int[] three = { SpawnLeft, SpawnRight, SpawnCenter };
        int[] four = { SpawnLeft, SpawnRight, SpawnCenterLeft, SpawnCenterRight };
        int[] set = count <= 2 ? two : (count == 3 ? three : four);
        return Spawns[set[Math.Max(0, Math.Min(index, set.Length - 1))]];
    }

    /// <summary>True once a player is far enough outside the frame (sideways or below) to count as fallen out.</summary>
    public bool IsFallenOut(float x, float y)
    {
        float m = GameTuning.KillMargin;
        return x < MinX - m || x > MaxX + m || y < MinY - m;
    }

    /// <summary>True once a bullet is far enough outside the frame that it can never matter again.</summary>
    public bool IsBulletGone(float x, float y)
    {
        float m = GameTuning.BulletMargin;
        return x < MinX - m || x > MaxX + m || y < MinY - m || y > MaxY + m;
    }
}

/// <summary>Every arena in the game. Each is mirrored left/right so neither side has an advantage.</summary>
public static class ArenaLibrary
{
    private const float Thin = 0.35f;
    // Shared frame: 15 wide by 7.2 tall (the camera adds room for the HUD above it).
    private const float MinX = -7.5f, MaxX = 7.5f, MinY = -3.4f, MaxY = 3.8f;

    private static PlatformRect Block(float centerX, float top, float width, float thickness = Thin)
        => new PlatformRect(centerX - width * 0.5f, centerX + width * 0.5f, top, top - thickness);

    /// <summary>Adds a block at +centerX and its mirror image at -centerX (or a single block when centerX is 0).</summary>
    private static void Mirrored(List<PlatformRect> list, float centerX, float top, float width, float thickness = Thin)
    {
        if (Math.Abs(centerX) > 0.0001f) list.Add(Block(-centerX, top, width, thickness));
        list.Add(Block(centerX, top, width, thickness));
    }

    private static SpawnPoint[] Spawns(float sideX, float sideY, float centerX, float centerY, float innerX, float innerY)
        => new[]
        {
            new SpawnPoint(-sideX, sideY), new SpawnPoint(sideX, sideY), new SpawnPoint(centerX, centerY),
            new SpawnPoint(-innerX, innerY), new SpawnPoint(innerX, innerY),
        };

    private static ArenaMap FloatingIsles()
    {
        var p = new List<PlatformRect>();
        Mirrored(p, 5.2f, -2.2f, 3.4f);     // outer islands
        Mirrored(p, 0f, -2.2f, 4.6f);       // low centre stone
        Mirrored(p, 3.0f, -1.1f, 2.2f);
        Mirrored(p, 6.0f, 0.0f, 2.0f);      // high outer perches
        Mirrored(p, 0f, 0.0f, 3.0f);
        Mirrored(p, 3.0f, 1.1f, 2.2f);
        Mirrored(p, 0f, 2.2f, 3.0f);
        return new ArenaMap("Floating Isles", MinX, MaxX, MinY, MaxY, p.ToArray(),
            Spawns(5.2f, -2.2f, 0f, -2.2f, 1.2f, -2.2f), 0.92f, 0.96f, 1.00f);
    }

    private static ArenaMap Crossroads()
    {
        var p = new List<PlatformRect>();
        Mirrored(p, 0f, -2.5f, 14.0f, 1.2f); // long floor with open ends
        Mirrored(p, 3.6f, -1.4f, 2.6f);
        Mirrored(p, 0f, -0.3f, 3.6f);
        Mirrored(p, 6.2f, -0.3f, 1.8f);
        Mirrored(p, 3.4f, 0.8f, 2.4f);
        Mirrored(p, 0f, 1.9f, 3.0f);
        return new ArenaMap("Crossroads", MinX, MaxX, MinY, MaxY, p.ToArray(),
            Spawns(5.8f, -2.5f, 0f, -2.5f, 1.0f, -2.5f), 1.00f, 0.96f, 0.90f);
    }

    private static ArenaMap ThePit()
    {
        var p = new List<PlatformRect>();
        Mirrored(p, 4.9f, -1.5f, 4.6f, 1.8f); // plateaus either side of the pit
        Mirrored(p, 1.6f, -0.4f, 1.6f);       // stepping stones over the pit
        Mirrored(p, 0f, 0.7f, 1.6f);
        Mirrored(p, 5.8f, -0.4f, 1.4f);       // cover on the plateaus
        Mirrored(p, 4.0f, 0.7f, 1.6f);
        return new ArenaMap("The Pit", MinX, MaxX, MinY, MaxY, p.ToArray(),
            Spawns(4.3f, -1.5f, 0f, 0.7f, 1.6f, -0.4f), 0.95f, 0.92f, 0.98f);
    }

    private static ArenaMap Pyramid()
    {
        var p = new List<PlatformRect>();
        const float Base = -3.6f;
        // Solid stepped blocks: cover for bullets, and open ledges at both ends to fall from.
        Mirrored(p, 6.3f, -2.5f, 1.8f, -2.5f - Base);
        Mirrored(p, 4.5f, -1.4f, 1.8f, -1.4f - Base);
        Mirrored(p, 2.7f, -0.3f, 1.8f, -0.3f - Base);
        Mirrored(p, 0f, 0.8f, 3.6f, 0.8f - Base);
        Mirrored(p, 4.6f, 0.8f, 1.8f);        // floating perches
        Mirrored(p, 2.6f, 1.9f, 1.8f);
        return new ArenaMap("Pyramid", MinX, MaxX, MinY, MaxY, p.ToArray(),
            Spawns(6.3f, -2.5f, 0f, 0.8f, 2.7f, -0.3f), 0.92f, 0.98f, 0.93f);
    }

    public static readonly IReadOnlyList<ArenaMap> All = new List<ArenaMap>
    {
        FloatingIsles(), Crossroads(), ThePit(), Pyramid(),
    };

    /// <summary>The map shown behind the lobby.</summary>
    public static ArenaMap Lobby => All[0];

    /// <summary>A random map that is not <paramref name="previous"/> (when there is more than one map).</summary>
    public static ArenaMap Next(Random rng, ArenaMap previous)
    {
        if (All.Count == 1) return All[0];
        ArenaMap pick;
        do { pick = All[rng.Next(All.Count)]; } while (pick == previous);
        return pick;
    }
}

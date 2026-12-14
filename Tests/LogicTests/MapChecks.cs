using System;
using System.Collections.Generic;

/// <summary>
/// Engine-independent checks of the v0.9 arenas (<see cref="ArenaLibrary"/>): geometry, mirror symmetry,
/// room to stand at every spawn point, and - by replaying jumps with the real <see cref="GameTuning"/>
/// numbers - that every platform can be reached from every other one. The jump replay is deliberately
/// pessimistic (slower, lower-jumping player, landing only with the body centre over the platform),
/// so a map that passes here is comfortably playable in the real game.
/// </summary>
internal static class MapChecks
{
    private static int checks;
    private static void Check(bool condition, string what)
    {
        checks++;
        if (!condition) throw new Exception("FAILED: " + what);
    }

    // The player's CapsuleCollider2D in the scene is 0.7 x 1.03 (offset y -0.12); the player is scaled by GameTuning.PlayerScale.
    private const float CapsuleWidth = 0.7f, CapsuleHeight = 1.03f;
    private static float BodyHalfWidth => CapsuleWidth * GameTuning.PlayerScale * 0.5f;
    private static float BodyHeight => CapsuleHeight * GameTuning.PlayerScale;

    // Pessimism factors applied when replaying jumps.
    private const float SpeedSafety = 0.9f, JumpSafety = 0.93f;

    private const float Eps = 0.0001f;

    private static bool Overlap(PlatformRect a, PlatformRect b) =>
        a.Left < b.Right - Eps && b.Left < a.Right - Eps && a.Bottom < b.Top - Eps && b.Bottom < a.Top - Eps;

    private static bool SameRect(PlatformRect a, PlatformRect b) =>
        Math.Abs(a.Left - b.Left) < Eps && Math.Abs(a.Right - b.Right) < Eps && Math.Abs(a.Top - b.Top) < Eps && Math.Abs(a.Bottom - b.Bottom) < Eps;

    /// <summary>Index of the platform a point on its top edge belongs to, or -1.</summary>
    private static int PlatformUnder(ArenaMap map, float x, float y)
    {
        for (int i = 0; i < map.Platforms.Length; i++)
        {
            PlatformRect p = map.Platforms[i];
            if (Math.Abs(p.Top - y) < Eps && x >= p.Left - Eps && x <= p.Right + Eps) return i;
        }
        return -1;
    }

    /// <summary>True when a standing body at (x, feetY) fits without touching any platform (apart from the one under it).</summary>
    private static bool BodyFits(ArenaMap map, float x, float feetY, float extraHeight = 0f)
    {
        float hw = BodyHalfWidth, top = feetY + BodyHeight + extraHeight;
        foreach (PlatformRect p in map.Platforms)
            if (x + hw > p.Left + Eps && x - hw < p.Right - Eps && feetY + Eps < p.Top - Eps && top > p.Bottom + Eps && p.Top > feetY + Eps)
                return false;
        return true;
    }

    // ---------------------------------------------------------------- jump replay

    /// <summary>Which platform a replayed flight ends on: its index, or -1 for "fell out of the map / never landed".</summary>
    private static int Fly(ArenaMap map, float startX, float startFeetY, bool jump, int dir1, int ticks1, int dir2)
    {
        float g = GameTuning.WorldGravity * GameTuning.GravityScale;
        float dt = GameTuning.FixedDeltaTime;
        float speed = GameTuning.MoveSpeed * SpeedSafety;
        float hw = BodyHalfWidth, h = BodyHeight;

        float x = startX, y = startFeetY;
        float vy = jump ? GameTuning.JumpSpeed * JumpSafety : 0f;
        for (int tick = 0; tick < 400; tick++)
        {
            int dir = tick < ticks1 ? dir1 : dir2;
            float prevX = x, prevY = y, prevVy = vy;
            vy -= g * dt;
            y += vy * dt;
            x += dir * speed * dt;

            // Walls: sideways movement into a block is simply cancelled.
            foreach (PlatformRect p in map.Platforms)
                if (x + hw > p.Left + Eps && x - hw < p.Right - Eps && y < p.Top - Eps && y + h > p.Bottom + Eps
                    && !(prevY >= p.Top - Eps && vy <= 0f)) // coming from above is a landing, handled below
                {
                    bool wasOverlappingX = prevX + hw > p.Left + Eps && prevX - hw < p.Right - Eps;
                    if (!wasOverlappingX) x = prevX;
                }

            // Ceilings.
            if (vy > 0f)
                foreach (PlatformRect p in map.Platforms)
                    if (x + hw > p.Left + Eps && x - hw < p.Right - Eps && prevY + h <= p.Bottom + Eps && y + h > p.Bottom)
                    {
                        y = p.Bottom - h;
                        vy = 0f;
                    }

            // Landing: falling through a top edge with the body centre over the platform.
            if (vy <= 0f)
                for (int i = 0; i < map.Platforms.Length; i++)
                {
                    PlatformRect p = map.Platforms[i];
                    if (prevY >= p.Top - Eps && y <= p.Top && x >= p.Left && x <= p.Right) return i;
                }

            if (map.IsFallenOut(x, y)) return -1;
        }
        return -1;
    }

    /// <summary>For every platform, the set of platforms a player can get to from it by one jump or one walk-off.</summary>
    private static List<int>[] BuildGraph(ArenaMap map)
    {
        int n = map.Platforms.Length;
        var graph = new List<int>[n];
        int[] dirs = { -1, 0, 1 };
        for (int a = 0; a < n; a++)
        {
            graph[a] = new List<int>();
            PlatformRect pa = map.Platforms[a];
            for (float x = pa.Left; x <= pa.Right + Eps; x += 0.1f)
            {
                float sx = Math.Min(x, pa.Right);
                if (!BodyFits(map, sx, pa.Top)) continue;
                foreach (bool jump in new[] { true, false })
                    foreach (int d1 in dirs)
                        foreach (int d2 in dirs)
                            for (int ticks1 = 0; ticks1 <= 40; ticks1 += 4)
                            {
                                int landed = Fly(map, sx, pa.Top, jump, d1, ticks1, d2);
                                if (landed >= 0 && landed != a && !graph[a].Contains(landed)) graph[a].Add(landed);
                            }
            }
        }
        return graph;
    }

    private static string Describe(PlatformRect p) => p.Left + ".." + p.Right + " @" + p.Top;

    private static HashSet<int> ReachableFrom(List<int>[] graph, int start)
    {
        var seen = new HashSet<int> { start };
        var queue = new Queue<int>();
        queue.Enqueue(start);
        while (queue.Count > 0)
        {
            int at = queue.Dequeue();
            foreach (int next in graph[at]) if (seen.Add(next)) queue.Enqueue(next);
        }
        return seen;
    }

    // ---------------------------------------------------------------- checks

    public static void Run()
    {
        // The replay itself must be sane before it is trusted: a flat jump covers some distance, a jump never goes through a roof.
        var open = new ArenaMap("flat", -7.5f, 7.5f, -3.4f, 3.8f,
            new[] { new PlatformRect(-1f, 1f, 0f, -0.3f), new PlatformRect(2.4f, 4f, 0f, -0.3f), new PlatformRect(8f, 9f, 0f, -0.3f), new PlatformRect(-1f, 1f, 0.9f, 0.8f) },
            new[] { new SpawnPoint(0, 0), new SpawnPoint(0, 0), new SpawnPoint(0, 0), new SpawnPoint(0, 0), new SpawnPoint(0, 0) }, 1, 1, 1);
        Check(Fly(open, 1f, 0f, true, 1, 1000, 1) == 1, "replay: a jump can clear a short gap (1.4 units) on the same level");
        Check(Fly(open, 1f, 0f, true, 1, 1000, 1) != 2, "replay: ...and does not reach a platform far away");
        // Under a low roof (0.9 above the floor, 0.8 for the body+jump) the jump is cut short but still lands back on the platform.
        Check(Fly(open, 0f, 0f, true, 0, 0, 0) != 3, "replay: roof blocks the jump instead of letting the player through it");
        float flatJumpReach = 0f;
        for (float gap = 0.5f; gap < 4f; gap += 0.05f)
        {
            var rects = new[] { new PlatformRect(-2f, 0f, 0f, -0.3f), new PlatformRect(gap, gap + 2f, 0f, -0.3f) };
            var gapMap = new ArenaMap("gap", -7.5f, 7.5f, -3.4f, 3.8f, rects,
                new[] { new SpawnPoint(0, 0), new SpawnPoint(0, 0), new SpawnPoint(0, 0), new SpawnPoint(0, 0), new SpawnPoint(0, 0) }, 1, 1, 1);
            if (Fly(gapMap, 0f, 0f, true, 1, 1000, 1) == 1) flatJumpReach = gap;
        }
        Check(flatJumpReach > 1.4f && flatJumpReach < 2.6f, "replay: flat jump reach is plausible (" + flatJumpReach + " units)");

        // ---- the library
        Check(ArenaLibrary.All.Count >= 4, "at least four maps");
        var names = new HashSet<string>();
        foreach (ArenaMap map in ArenaLibrary.All)
        {
            string tag = "[" + map.Name + "] ";
            Check(names.Add(map.Name) && map.Name.Length > 0, tag + "unique name");
            Check(map.Width >= 14f && map.Height >= 6f, tag + "bigger than the v0.8 arena (v0.8 visible area 9.8 x 5.6)");
            Check(map.Platforms.Length >= 8, tag + "enough platforms (" + map.Platforms.Length + ")");

            // geometry
            for (int i = 0; i < map.Platforms.Length; i++)
            {
                PlatformRect p = map.Platforms[i];
                Check(p.Width > 0.5f && p.Height >= 0.3f, tag + "platform " + i + " has a real size");
                Check(p.Left >= map.MinX - Eps && p.Right <= map.MaxX + Eps, tag + "platform " + i + " inside the frame sideways");
                Check(p.Top >= map.MinY && p.Top <= map.MaxY, tag + "platform " + i + " top inside the frame");
                for (int j = i + 1; j < map.Platforms.Length; j++)
                    Check(!Overlap(p, map.Platforms[j]), tag + "platforms " + i + " and " + j + " do not overlap");
            }

            // mirror symmetry: nobody gets the better side
            foreach (PlatformRect p in map.Platforms)
            {
                var mirror = new PlatformRect(-p.Right, -p.Left, p.Top, p.Bottom);
                bool found = false;
                foreach (PlatformRect q in map.Platforms) if (SameRect(mirror, q)) found = true;
                Check(found, tag + "mirrored platform exists for " + p.Left + ".." + p.Right + " @" + p.Top);
            }
            Check(Math.Abs(map.MinX + map.MaxX) < Eps, tag + "frame centred on x=0");
            Check(Math.Abs(map.Spawns[ArenaMap.SpawnLeft].X + map.Spawns[ArenaMap.SpawnRight].X) < Eps
                  && Math.Abs(map.Spawns[ArenaMap.SpawnLeft].Y - map.Spawns[ArenaMap.SpawnRight].Y) < Eps, tag + "left/right spawns mirror each other");
            Check(Math.Abs(map.Spawns[ArenaMap.SpawnCenterLeft].X + map.Spawns[ArenaMap.SpawnCenterRight].X) < Eps
                  && Math.Abs(map.Spawns[ArenaMap.SpawnCenterLeft].Y - map.Spawns[ArenaMap.SpawnCenterRight].Y) < Eps, tag + "inner spawns mirror each other");
            Check(Math.Abs(map.Spawns[ArenaMap.SpawnCenter].X) < Eps, tag + "centre spawn is in the middle");
            Check(Math.Abs(map.Spawns[ArenaMap.SpawnLeft].X) > 3f, tag + "the two main spawns start far apart");

            // spawns: on a platform top, with room to stand and to jump
            for (int s = 0; s < map.Spawns.Length; s++)
            {
                SpawnPoint sp = map.Spawns[s];
                int under = PlatformUnder(map, sp.X, sp.Y);
                Check(under >= 0, tag + "spawn " + s + " stands on a platform top");
                Check(BodyFits(map, sp.X, sp.Y, extraHeight: 0.6f), tag + "spawn " + s + " has headroom for the body plus a short jump");
                Check(map.Platforms[under].Right - sp.X >= BodyHalfWidth && sp.X - map.Platforms[under].Left >= BodyHalfWidth, tag + "spawn " + s + " is not on the very edge");
                Check(!map.IsFallenOut(sp.X, sp.Y), tag + "spawn " + s + " is inside the map");
            }
            for (int count = 2; count <= 4; count++)
            {
                var used = new HashSet<string>();
                for (int i = 0; i < count; i++)
                {
                    SpawnPoint sp = map.SpawnFor(i, count);
                    Check(used.Add(sp.X + "/" + sp.Y), tag + count + " players: spawn " + i + " is its own point");
                }
            }
            Check(map.SpawnFor(0, 2).X < 0 && map.SpawnFor(1, 2).X > 0, tag + "Player1 starts left, Player2 right");

            // open sides: nothing stops a player leaving, and leaving is final
            Check(!map.IsFallenOut(map.MinX - 1f, 0f) && !map.IsFallenOut(map.MaxX + 1f, 0f), tag + "a step outside the frame is not yet fatal");
            Check(map.IsFallenOut(map.MinX - GameTuning.KillMargin - 0.1f, 0f) && map.IsFallenOut(map.MaxX + GameTuning.KillMargin + 0.1f, 0f), tag + "far outside the sides is fatal");
            Check(map.IsFallenOut(0f, map.MinY - GameTuning.KillMargin - 0.1f), tag + "falling below the map is fatal");
            Check(!map.IsFallenOut(0f, map.MaxY + 10f), tag + "there is no ceiling kill: jumping high is safe");
            Check(!map.IsBulletGone(map.MaxX + 1f, 0f) && map.IsBulletGone(map.MaxX + GameTuning.BulletMargin + 0.1f, 0f), tag + "bullets fly out of the open sides and are cleaned up");

            // reachability: every platform from every platform
            List<int>[] graph = BuildGraph(map);
            var problems = new List<string>();
            for (int a = 0; a < map.Platforms.Length; a++)
            {
                HashSet<int> reach = ReachableFrom(graph, a);
                for (int b = 0; b < map.Platforms.Length; b++)
                    if (!reach.Contains(b))
                        problems.Add("[" + Describe(map.Platforms[a]) + "] cannot reach [" + Describe(map.Platforms[b]) + "]");
            }
            foreach (string problem in problems) Console.WriteLine("  " + tag + problem);
            Check(problems.Count == 0, tag + "every platform can reach every other (" + problems.Count + " problems)");
            int edges = 0;
            foreach (List<int> list in graph) edges += list.Count;
            Console.WriteLine("  map " + map.Name + ": " + map.Platforms.Length + " platforms, " + edges + " jump links, every platform reachable from every other");
        }

        // ---- picking maps
        Check(ArenaLibrary.Lobby == ArenaLibrary.All[0], "the lobby shows the first map");
        var rng = new Random(3);
        ArenaMap previous = ArenaLibrary.Lobby;
        var seen = new HashSet<string>();
        for (int i = 0; i < 500; i++)
        {
            ArenaMap next = ArenaLibrary.Next(rng, previous);
            Check(next != previous, "a new round never repeats the previous map");
            seen.Add(next.Name);
            previous = next;
        }
        Check(seen.Count == ArenaLibrary.All.Count, "every map gets played");

        bool bad = false;
        try { new ArenaMap("x", 0, 1, 0, 1, new PlatformRect[0], new SpawnPoint[2], 0, 0, 0); } catch (ArgumentException) { bad = true; }
        Check(bad, "an arena needs five spawn points");

        Console.WriteLine("PASS: " + checks + " checks on ArenaLibrary (geometry, symmetry, spawns, open sides, jump reachability).");
    }
}

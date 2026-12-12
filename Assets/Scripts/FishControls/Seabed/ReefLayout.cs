using System.Collections.Generic;
using UnityEngine;

namespace FishGame
{
    /// <summary>
    /// This match's reef layout, rolled from one seed. Whoever generates the seabed first rolls it; the host's
    /// seed then travels to every client with the seabed heights (<see cref="TerrainNetSync"/>), so everyone
    /// plays the same layout and every scene load (each rematch) brings a new one.
    ///
    /// The drop-off: one side of the arena falls away into deep water - a lip
    /// wandering 26-50 m in from that side's wall, a steep face, then a slope down to the glass - and that
    /// wall is the one that lifts when the exit opens (<see cref="MatchManager"/>). The cliff is cut into the
    /// host's heights before they're shared, so clients just receive it; only the wall's glass skirt (so
    /// nobody slips under it) is fitted on every machine, from the final heights.
    ///
    /// The zones: a kelp forest on one flank of the drop-off and a coral garden on the other, and open sand
    /// across the arena from it. <see cref="KelpForests"/> packs its forests into the kelp zone and
    /// <see cref="CoralReefs"/> its reefs into the garden, leaving a couple of each out on neutral ground;
    /// the open sand gets nothing, and the reef clears the seabed scatter off it too. Everything that reads the
    /// zones is placed after the seed is settled, so it matches on every machine.
    ///
    /// The rocks: where the big rock formations stand (<see cref="UnderwaterSetPieces"/> moves them there) and
    /// the chase pillars (<see cref="ReefPillars"/> builds them) - spots off the open sand and the drop-off, apart
    /// from each other and from the tasks and spawns. Pillars stand in a ring round the middle, which is kept
    /// for the centrepiece: a cave rock (<see cref="ReefPillars"/> builds that too) near the middle, off the tasks
    /// and the open sand. Everything else keeps clear of them (<see cref="KelpForests.KeepClearPoints"/>).
    /// </summary>
    public static class ReefLayout
    {
        // The drop-off's shape, in metres.
        const float LipBase = 38f;          // how far in from the wall the lip runs, on average...
        const float LipWobble = 12f;        // ...give or take this much, wandering along the wall
        const float LipWaviness = 0.015f;   // how fast it wanders (Perlin frequency per metre along the wall)
        const float FaceDepth = 16f;        // the face below the lip (was 32 over 10 m: a wall; now ~40-50 degrees)
        const float FaceWidth = 20f;
        const float SlopeDepth = 10f;       // the further fall from the foot of the face to the wall
        const float SkirtMargin = 4f;       // the glass reaches this far below the deepest seabed along the wall
        const float SkirtReach = 25f;       // how far in from the wall to look for that deepest point

        // The zones' placement, in metres from the arena's middle (along the drop-off's flank / towards it).
        // Big: each zone is about a sixth of the arena, so you know which one you're in.
        static readonly Vector2 FlankOut = new Vector2(62f, 72f);
        static readonly Vector2 FlankAlong = new Vector2(-20f, 20f);
        static readonly Vector2 KelpRadius = new Vector2(60f, 68f);
        static readonly Vector2 CoralRadius = new Vector2(58f, 66f);
        static readonly Vector2 SandBack = new Vector2(72f, 82f);
        static readonly Vector2 SandRadius = new Vector2(60f, 68f);

        // The rocks.
        const int FormationCount = 3;
        const float FormationSpacing = 85f;       // between formations
        const float FormationFromMiddle = 55f;    // at least this far out, leaving the middle for the centrepiece
        const float FormationFromWalls = 30f;
        const int PillarCount = 8;
        const float PillarSpacing = 30f;
        static readonly Vector2 PillarRing = new Vector2(32f, 100f);   // metres from the middle
        const float PillarFromFormations = 35f;
        const float PillarFromWalls = 20f;
        const float PillarClearRadius = 6f;       // the footprint other things keep off
        const float RockFromTasks = 22f;          // from tasks and spawns
        const float CaveRadius = 24f;             // the cave's footprint (passages reach ~20 m out, plus their walls)
        const float CaveFromMiddle = 35f;         // its centre at most this far from the middle
        const float CaveFromTasks = CaveRadius + 8f;
        const int CliffCaveCount = 3;
        const float CliffCaveRadius = 18f;        // a cliff cave's footprint round its chamber (its flank passage reaches 16 m)
        const float CliffCaveOut = 15.5f;         // pivot this far past the lip: down the face, in a levelled notch
        const float CliffChamberAhead = 3f;       // the chamber's middle, in front of the pivot (model space)
        const float CliffCaveFromEnds = 32f;      // from the side walls
        const float CliffCaveSpacing = 48f;       // between cliff caves (each flank passage reaches 16 m)
        const float CliffMouthReach = 12f;        // the mouth's end, this far out from the pivot (ReefPillars.CliffCave)
        const float CliffMouthFromWall = 8f;      // ...and at least this far in from the glass, room to swim in
        const float CliffFloorInner = 7.5f, CliffFloorOuter = 11f;
        const float CliffFlankReach = 22f, CliffFlankInner = 3.5f, CliffFlankOuter = 7f;  // the strip out the flanks

        static readonly Vector3[] Sides = { Vector3.forward, Vector3.right, Vector3.back, Vector3.left };

        /// <summary>Set before the seabed is generated to replay a layout (testing); 0 rolls a new one.</summary>
        public static int ForceSeed;

        /// <summary>This match's seed, or 0 before one exists.</summary>
        public static int Seed { get; private set; }

        /// <summary>Flat direction out of the arena on the drop-off side.</summary>
        public static Vector3 CliffDirection { get; private set; } = Vector3.forward;

        static float s_lipPhase;

        public enum ZoneKind { None, Kelp, Coral, Sand }

        /// <summary>A round patch of the seabed (only x/z matter).</summary>
        public struct Zone
        {
            public Vector3 centre;
            public float radius;
            public bool Contains(Vector3 p, float margin = 0f)
            {
                float dx = p.x - centre.x, dz = p.z - centre.z, r = radius + margin;
                return dx * dx + dz * dz < r * r;
            }
        }

        /// <summary>False before a layout exists, or in a scene with no arena walls to lay it out in.</summary>
        public static bool HasZones { get; private set; }
        public static Zone Kelp { get; private set; }
        public static Zone Coral { get; private set; }
        public static Zone Sand { get; private set; }

        /// <summary>A rock's spot: x/z (y unset until it is dropped on the sand), turn and size.</summary>
        public struct Spot { public Vector3 position; public float yaw; public float scale; }

        /// <summary>Where the big rock formations go, in order.</summary>
        public static readonly List<Spot> Formations = new List<Spot>();
        /// <summary>Where the chase pillars go.</summary>
        public static readonly List<Spot> Pillars = new List<Spot>();
        /// <summary>The arena's middle (kept for the centrepiece).</summary>
        public static Vector3 Middle { get; private set; }
        /// <summary>The centrepiece cave rock's spot (when <see cref="HasCave"/>).</summary>
        public static Spot Cave { get; private set; }
        public static bool HasCave { get; private set; }
        /// <summary>Caves set into the foot of the drop-off, mouths out to the deep (model -Z faces <see cref="CliffDirection"/>).</summary>
        public static readonly List<Spot> CliffCaves = new List<Spot>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            Seed = 0;
            HasZones = false;
            Formations.Clear();
            Pillars.Clear();
            HasCave = false;
            CliffCaves.Clear();
            TerrainNetSync.SeabedChanged -= FitWalls;
            TerrainNetSync.SeabedChanged += FitWalls;
        }

        /// <summary>Roll a new layout (or <see cref="ForceSeed"/>'s).</summary>
        public static void Roll() => Use(ForceSeed != 0 ? ForceSeed : new System.Random().Next(1, int.MaxValue));

        /// <summary>Take a layout by its seed (the host's, received with its seabed).</summary>
        public static void Use(int seed)
        {
            if (seed == 0) return;
            Seed = seed;
            var rng = new System.Random(seed);
            CliffDirection = Sides[rng.Next(Sides.Length)];
            s_lipPhase = (float)rng.NextDouble() * 1000f;
            LayOutZones(rng);
        }

        static void LayOutZones(System.Random rng)
        {
            HasZones = false;
            var walls = ArenaWalls.Instance;
            if (walls == null || walls.Count == 0) return;
            Vector3 middle = Vector3.zero;
            for (int i = 0; i < walls.Count; i++)
                if (walls.Describe(i, out var home, out _, out _, out _, out _, out _)) middle += home;
            middle /= walls.Count;

            Vector3 f = CliffDirection, r = Vector3.Cross(Vector3.up, f);
            float kelpSide = rng.Next(2) == 0 ? 1f : -1f;
            Kelp = new Zone
            {
                centre = middle + r * (kelpSide * Roll(rng, FlankOut)) + f * Roll(rng, FlankAlong),
                radius = Roll(rng, KelpRadius),
            };
            Coral = new Zone
            {
                centre = middle - r * (kelpSide * Roll(rng, FlankOut)) + f * Roll(rng, FlankAlong),
                radius = Roll(rng, CoralRadius),
            };
            Sand = new Zone
            {
                centre = middle - f * Roll(rng, SandBack) + r * Mathf.Lerp(-10f, 10f, (float)rng.NextDouble()),
                radius = Roll(rng, SandRadius),
            };
            HasZones = true;
            Middle = middle;
            PlaceRocks(rng);
            PlaceCliffCaves(rng);
        }

        // Spread the cliff caves along the drop-off (one per stretch of it), just past the foot of the face.
        static void PlaceCliffCaves(System.Random rng)
        {
            CliffCaves.Clear();
            var walls = ArenaWalls.Instance;
            int wall = CliffWall;
            if (wall < 0 || !walls.Describe(wall, out var home, out var outward, out var along, out float half, out _, out _))
                return;
            float lo = float.MinValue, hi = float.MaxValue;   // how far the cliff runs along its wall
            for (int j = 0; j < walls.Count; j++)
            {
                if (j == wall || !walls.Describe(j, out var h2, out var o2, out _, out float half2, out _, out _)) continue;
                float side = Vector3.Dot(o2, along);
                if (Mathf.Abs(side) < 0.7f) continue;
                float at = Vector3.Dot(h2 - home, along) - Mathf.Sign(side) * half2;
                if (side > 0f) hi = Mathf.Min(hi, at); else lo = Mathf.Max(lo, at);
            }
            if (lo == float.MinValue || hi == float.MaxValue) return;
            lo += CliffCaveFromEnds; hi -= CliffCaveFromEnds;
            if (hi <= lo) return;

            var tasks = KelpForests.FixedKeepClearPoints();
            float yaw = Quaternion.LookRotation(-CliffDirection).eulerAngles.y;
            float stretch = (hi - lo) / CliffCaveCount;
            for (int k = 0; k < CliffCaveCount; k++)
            {
                for (int tries = 0; tries < 24; tries++)
                {
                    float s = lo + stretch * (k + 0.15f + 0.7f * (float)rng.NextDouble());
                    float inward = LipAt(s) - CliffCaveOut;
                    if (inward - CliffMouthReach < CliffMouthFromWall) continue;   // the lip runs too close to the wall here
                    Vector3 p = home + along * s - outward * (inward + half);
                    var spot = new Spot { position = p, yaw = yaw, scale = 1f };
                    if (Near(tasks, CliffChamber(spot), CliffCaveRadius + 4f)) continue;
                    if (Near(CliffCaves, p, CliffCaveSpacing)) continue;   // flank passages must not run into each other
                    CliffCaves.Add(spot);
                    break;
                }
            }
        }

        /// <summary>The middle of a cliff cave's chamber (on its floor line).</summary>
        public static Vector3 CliffChamber(Spot s) =>
            s.position + Quaternion.Euler(0f, s.yaw, 0f) * Vector3.back * CliffChamberAhead;

        static void PlaceRocks(System.Random rng)
        {
            Formations.Clear();
            Pillars.Clear();
            var walls = ArenaWalls.Instance;
            var tasks = KelpForests.FixedKeepClearPoints();
            float span = 0f;
            for (int i = 0; i < walls.Count; i++)
                if (walls.Describe(i, out var home, out _, out _, out _, out _, out _))
                    span = Mathf.Max(span, Flat(home - Middle).magnitude);

            // The cave first, as near the middle as the tasks and the open sand allow.
            HasCave = false;
            for (int tries = 0; tries < 300 && !HasCave; tries++)
            {
                Vector3 p = Middle + RandomFlat(rng, CaveFromMiddle * Mathf.Min(1f, 0.3f + tries / 100f));
                if (Sand.Contains(p, CaveRadius) || NearDropOff(p, CaveRadius) || Near(tasks, p, CaveFromTasks)) continue;
                Cave = new Spot { position = p, yaw = (float)rng.NextDouble() * 360f, scale = 1f };
                HasCave = true;
            }

            for (int tries = 0; Formations.Count < FormationCount && tries < 400; tries++)
            {
                Vector3 p = Middle + RandomFlat(rng, span);
                if (!walls.Inside(p, FormationFromWalls) || Flat(p - Middle).magnitude < FormationFromMiddle) continue;
                if (NearCave(p, 30f)) continue;
                if (Sand.Contains(p, 20f) || NearDropOff(p, 20f) || Near(tasks, p, RockFromTasks)) continue;
                if (Near(Formations, p, FormationSpacing)) continue;
                Formations.Add(new Spot { position = p, yaw = (float)rng.NextDouble() * 360f, scale = 1f });
            }

            // At most this many per quarter of the arena, so they don't all bunch on one side.
            int perQuarter = (PillarCount + 3) / 4 + 1;
            var inQuarter = new int[4];
            for (int tries = 0; Pillars.Count < PillarCount && tries < 600; tries++)
            {
                float a = (float)(rng.NextDouble() * Mathf.PI * 2f);
                float d = Mathf.Lerp(PillarRing.x, PillarRing.y, Mathf.Sqrt((float)rng.NextDouble()));
                Vector3 p = Middle + new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d);
                if (!walls.Inside(p, PillarFromWalls) || Sand.Contains(p, 6f) || NearDropOff(p, 10f) || NearCave(p, 12f)) continue;
                if (Near(tasks, p, RockFromTasks) || Near(Formations, p, PillarFromFormations) || Near(Pillars, p, PillarSpacing)) continue;
                int q = (p.x > Middle.x ? 1 : 0) + (p.z > Middle.z ? 2 : 0);
                if (inQuarter[q] >= perQuarter) continue;
                inQuarter[q]++;
                Pillars.Add(new Spot
                {
                    position = p,
                    yaw = (float)rng.NextDouble() * 360f,
                    scale = Mathf.Lerp(0.85f, 1.2f, (float)rng.NextDouble()),
                });
            }
        }

        /// <summary>Is <paramref name="p"/> within <paramref name="margin"/> metres of a pillar's footprint?</summary>
        public static bool NearPillar(Vector3 p, float margin) => Near(Pillars, p, PillarClearRadius + margin);

        /// <summary>Is <paramref name="p"/> within <paramref name="margin"/> metres of the cave rock's footprint?</summary>
        public static bool NearCave(Vector3 p, float margin)
        {
            if (HasCave && Flat(Cave.position - p).sqrMagnitude < (CaveRadius + margin) * (CaveRadius + margin)) return true;
            foreach (var s in CliffCaves)
                if (Flat(CliffChamber(s) - p).sqrMagnitude < (CliffCaveRadius + margin) * (CliffCaveRadius + margin)) return true;
            return false;
        }

        /// <summary>The pillars' spots and the cave's footprint (its middle and a ring round it), for things that
        /// keep clear of them by distance to a point.</summary>
        public static IEnumerable<Vector3> PillarPoints()
        {
            foreach (var s in Pillars) yield return s.position;
            foreach (var s in CliffCaves) yield return CliffChamber(s);
            if (!HasCave) yield break;
            yield return Cave.position;
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4f;
                yield return Cave.position + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (CaveRadius * 0.6f);
            }
        }

        static bool NearDropOff(Vector3 p, float margin) =>
            OnDropOff(p) || OnDropOff(p + CliffDirection * margin);

        static Vector3 RandomFlat(System.Random rng, float span) =>
            new Vector3(Mathf.Lerp(-span, span, (float)rng.NextDouble()), 0f, Mathf.Lerp(-span, span, (float)rng.NextDouble()));

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        static bool Near(List<Vector3> points, Vector3 p, float d)
        {
            foreach (var q in points)
                if (Flat(q - p).sqrMagnitude < d * d) return true;
            return false;
        }

        static bool Near(List<Spot> spots, Vector3 p, float d)
        {
            foreach (var s in spots)
                if (Flat(s.position - p).sqrMagnitude < d * d) return true;
            return false;
        }

        static float Roll(System.Random rng, Vector2 range) => Mathf.Lerp(range.x, range.y, (float)rng.NextDouble());

        /// <summary>The zone <paramref name="p"/> is in (or within <paramref name="margin"/> metres of); the open
        /// sand wins where zones overlap, then the kelp.</summary>
        public static ZoneKind ZoneAt(Vector3 p, float margin = 0f)
        {
            if (!HasZones) return ZoneKind.None;
            if (Sand.Contains(p, margin)) return ZoneKind.Sand;
            if (Kelp.Contains(p, margin)) return ZoneKind.Kelp;
            if (Coral.Contains(p, margin)) return ZoneKind.Coral;
            return ZoneKind.None;
        }

        /// <summary>Neither in a zone (with <paramref name="margin"/>) nor on the drop-off: where strays may go.</summary>
        public static bool Neutral(Vector3 p, float margin) => ZoneAt(p, margin) == ZoneKind.None && !OnDropOff(p);

        /// <summary>Is <paramref name="p"/> past the drop-off's lip?</summary>
        public static bool OnDropOff(Vector3 p)
        {
            var walls = ArenaWalls.Instance;
            int wall = CliffWall;
            return wall >= 0 && walls.Describe(wall, out var home, out var outward, out var along, out float half, out _, out _)
                   && Drop(p, home, outward, along, half) > 0f;
        }

        /// <summary>A random point in <paramref name="zone"/>, no further out than <paramref name="reach"/> of its
        /// radius (uniform by area).</summary>
        public static Vector3 PointIn(Zone zone, System.Random rng, float reach = 1f)
        {
            float a = (float)(rng.NextDouble() * Mathf.PI * 2f);
            float d = zone.radius * reach * Mathf.Sqrt((float)rng.NextDouble());
            return zone.centre + new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d);
        }

        /// <summary>The arena wall on the drop-off side (the exit), or -1.</summary>
        public static int CliffWall
        {
            get
            {
                var walls = ArenaWalls.Instance;
                if (Seed == 0 || walls == null) return -1;
                for (int i = 0; i < walls.Count; i++)
                    if (walls.Describe(i, out _, out var outward, out _, out _, out _, out _) &&
                        Vector3.Dot(outward, CliffDirection) > 0.7f) return i;
                return -1;
            }
        }

        /// <summary>Cut the drop-off into freshly generated seabed vertices (local to <paramref name="terrain"/>).</summary>
        public static void ShapeSeabed(Transform terrain, Vector3[] verts)
        {
            var walls = ArenaWalls.Instance;
            int wall = CliffWall;
            if (wall < 0 || !walls.Describe(wall, out var home, out var outward, out var along, out float half, out _, out _))
            {
                FlattenUnderCave(terrain, verts);
                return;
            }

            float yScale = Mathf.Max(1e-4f, terrain.lossyScale.y);
            for (int i = 0; i < verts.Length; i++)
            {
                Vector3 p = terrain.TransformPoint(verts[i]);
                verts[i].y -= Drop(p, home, outward, along, half) / yScale;
            }
            FlattenUnderCave(terrain, verts);
            foreach (var s in CliffCaves) LevelCliffFloor(terrain, verts, s);
        }

        // Level the slope under a cliff cave to the height at its chamber's middle (lowering the back, raising the
        // mouth), easing back to the slope round it: a round patch under the chamber, plus a strip out both flanks
        // so the side tunnel and the squeeze come out onto open sand (the foot of the cliff wanders up and down).
        static void LevelCliffFloor(Transform terrain, Vector3[] verts, Spot spot)
        {
            Vector3 c = CliffChamber(spot);
            Vector3 flank = Quaternion.Euler(0f, spot.yaw, 0f) * Vector3.right;
            float sum = 0f; int n = 0;
            for (int i = 0; i < verts.Length; i++)
            {
                Vector3 p = terrain.TransformPoint(verts[i]);
                if (Flat(p - c).sqrMagnitude < 2.5f * 2.5f) { sum += p.y; n++; }
            }
            if (n == 0) return;
            float level = sum / n;
            for (int i = 0; i < verts.Length; i++)
            {
                Vector3 p = terrain.TransformPoint(verts[i]);
                Vector3 off = Flat(p - c);
                float d = off.magnitude;
                float a = Vector3.Dot(off, flank);
                float strip = (off - flank * Mathf.Clamp(a, -CliffFlankReach, CliffFlankReach)).magnitude;
                float t = Mathf.Max(Mathf.Clamp01((CliffFloorOuter - d) / (CliffFloorOuter - CliffFloorInner)),
                                    Mathf.Clamp01((CliffFlankOuter - strip) / (CliffFlankOuter - CliffFlankInner)));
                if (t <= 0f) continue;
                p.y = Mathf.Lerp(p.y, level, t * t * (3f - 2f * t));
                verts[i] = terrain.InverseTransformPoint(p);
            }
        }

        // Press the sand under the cave rock down to one level (the lowest near its middle), easing back to the
        // dunes round its edge, so no dune pokes up into its tunnels or fills the squeeze.
        static void FlattenUnderCave(Transform terrain, Vector3[] verts)
        {
            if (!HasCave) return;
            Vector3 c = Cave.position;
            float level = float.MaxValue;
            for (int i = 0; i < verts.Length; i++)
            {
                Vector3 p = terrain.TransformPoint(verts[i]);
                if (Flat(p - c).sqrMagnitude < 14f * 14f) level = Mathf.Min(level, p.y);
            }
            if (level == float.MaxValue) return;
            float inner = CaveRadius + 2f, outer = CaveRadius + 12f;
            for (int i = 0; i < verts.Length; i++)
            {
                Vector3 p = terrain.TransformPoint(verts[i]);
                float d = Flat(p - c).magnitude;
                if (d >= outer || p.y <= level) continue;
                float t = Mathf.Clamp01((outer - d) / (outer - inner));
                p.y = Mathf.Lerp(p.y, level, t * t * (3f - 2f * t));
                verts[i] = terrain.InverseTransformPoint(p);
            }
        }

        // How far in from the cliff wall the lip runs, s metres along it.
        static float LipAt(float s) =>
            LipBase + (Mathf.PerlinNoise(s * LipWaviness + s_lipPhase, 0.37f) * 2f - 1f) * LipWobble;

        // How far below the generated seabed the drop-off puts the point p.
        static float Drop(Vector3 p, Vector3 home, Vector3 outward, Vector3 along, float half)
        {
            float inward = -Vector3.Dot(p - home, outward) - half;   // metres in from the wall's inner face
            float s = Vector3.Dot(p - home, along);                   // metres along the wall
            float lip = LipAt(s);
            float past = lip - inward;                                // metres past the lip, towards the wall
            if (past <= 0f) return 0f;

            float t = Mathf.Clamp01(past / FaceWidth);
            return FaceDepth * t * t * (3f - 2f * t) + SlopeDepth * Mathf.Min(past / LipBase, 1.5f);
        }

        // Every time the seabed settles: stretch the drop-off wall's glass down past the deepest seabed beside it.
        static void FitWalls()
        {
            var walls = ArenaWalls.Instance;
            if (walls == null) return;
            walls.ClearSkirts();

            int wall = CliffWall;
            var terrain = Object.FindAnyObjectByType<TestTerrain>();
            if (wall < 0 || terrain == null || !terrain.TryGetComponent(out MeshFilter mf) || mf.sharedMesh == null) return;
            if (!walls.Describe(wall, out var home, out var outward, out var along, out float half, out float gapMin, out float gapMax))
                return;

            float deepest = float.MaxValue;
            var verts = mf.sharedMesh.vertices;
            var tr = terrain.transform;
            for (int i = 0; i < verts.Length; i++)
            {
                Vector3 p = tr.TransformPoint(verts[i]);
                float inward = -Vector3.Dot(p - home, outward) - half;
                float s = Vector3.Dot(p - home, along);
                if (inward > SkirtReach || s < gapMin - 5f || s > gapMax + 5f) continue;
                if (p.y < deepest) deepest = p.y;
            }
            if (deepest < float.MaxValue) walls.SetSkirt(wall, deepest - SkirtMargin);
        }
    }
}

using System.Collections.Generic;
using UnityEngine;

namespace FishGame
{
    /// <summary>
    /// Builds a cave out of the reef's own rock prefabs (<see cref="ReefPieces.caveWalls"/>/<see cref="ReefPieces.caveRoofs"/>):
    /// along each passage, a rock wall either side and a slab across the top, bulked up with more rock on the roof so it
    /// reads as a rocky hill with holes in it. The ends of each passage are left open (the mouths). Then any rock that
    /// pokes into the passage is shoved back out of it, so the shark always fits through.
    /// </summary>
    /// <summary>A built cave's passages (the middle of each one's open tube), for tests and gizmos.</summary>
    public class ReefCave : MonoBehaviour
    {
        [System.Serializable] public struct Point { public Vector3 at; public bool mouth; }
        public List<Point> line = new List<Point>();

        /// <summary>Every live cave, so the audio can ask how deep inside one the listener is.</summary>
        public static readonly List<ReefCave> All = new List<ReefCave>();
        void OnEnable() { All.Add(this); }
        void OnDisable() { All.Remove(this); }

        /// <summary>0 well outside every cave, 1 inside a passage (eased over <paramref name="fade"/> metres).</summary>
        public static float Inside(Vector3 p, float fade = 14f)
        {
            float best = float.MaxValue;
            for (int c = 0; c < All.Count; c++)
            {
                var l = All[c].line;
                for (int i = 0; i + 1 < l.Count; i++)
                {
                    var a = l[i].at; var b = l[i + 1].at;
                    var ab = b - a;
                    if (ab.sqrMagnitude > 64f) continue;                // separate passages share one list
                    float t = ab.sqrMagnitude < 1e-4f ? 0f : Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude);
                    best = Mathf.Min(best, (p - (a + ab * t)).magnitude);
                }
            }
            return best == float.MaxValue ? 0f : Mathf.Clamp01(1f - Mathf.Max(0f, best - 4f) / fade);
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.cyan;
            for (int i = 0; i + 1 < line.Count; i++)
                if (Vector3.Distance(line[i].at, line[i + 1].at) < 8f) Gizmos.DrawLine(line[i].at, line[i + 1].at);
        }
    }

    public static class ReefCaveBuilder
    {
        const float Step = 4.5f;             // metres between wall/roof rocks along a passage
        const float WallSink = 1.2f;         // walls start this far under the sand
        const float ClearRadius = 2.2f;      // the passage kept open: a tube this thick...
        const float ClearHeight = 2.7f;      // ...its middle this high over the floor
        const float Shove = 0.6f;
        const float MouthApproach = 8f;   // metres kept clear out past each passage end
        const int ShovePasses = 20;

        /// <summary>
        /// Build a cave at <paramref name="origin"/> (on the floor line), turned to <paramref name="yaw"/>. Each passage is
        /// a polyline in the cave's own space (x right, z forward, on the floor); its two ends are the mouths.
        /// </summary>
        public static GameObject Build(string name, Transform parent, Vector3 origin, float yaw, IList<Vector3[]> passages,
                                       float width, float height, ReefPieces pieces, System.Random rng, MeshCollider seabed)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.SetPositionAndRotation(origin, Quaternion.Euler(0f, yaw, 0f));

            var line = new List<(Vector3 at, Vector3 along, bool end)>();
            foreach (var passage in passages) Sample(root, passage, line);
            var walls = new List<Transform>();

            foreach (var (at, along, end) in line)
            {
                Vector3 side = Vector3.Cross(Vector3.up, along).normalized;
                float floor = Floor(seabed, at, origin.y);
                for (int s = -1; s <= 1; s += 2)
                    walls.Add(Wall(root, pieces, rng, seabed, at + side * s * width * 0.5f, side * s, along, height));
                if (!end) Roof(root, pieces, rng, at, floor, side, width, height);
            }
            // Bulk: rock heaped on the roof between the slabs (closed roof rocks: seen from below through the gaps), closing the gaps between them and making it a hill,
            // not a pipe.
            for (int i = 0; i + 1 < line.Count; i++)
            {
                if (Vector3.Distance(line[i].at, line[i + 1].at) > Step * 1.6f) continue;   // next passage
                if (line[i].end && line[i + 1].end) continue;
                Vector3 at = (line[i].at + line[i + 1].at) * 0.5f;
                Vector3 side = Vector3.Cross(Vector3.up, line[i].along).normalized;
                float floor = Floor(seabed, at, origin.y);
                var rock = Make(Pick(pieces.caveRoofs, rng), root);
                rock.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f) * rock.rotation;
                rock.localScale *= (height * Mathf.Lerp(0.8f, 1.2f, (float)rng.NextDouble())) / Mathf.Max(0.1f, Measure(rock).size.y);
                Bounds b = Measure(rock);
                Vector3 to = at + side * Mathf.Lerp(-width * 0.3f, width * 0.3f, (float)rng.NextDouble());
                rock.position += new Vector3(to.x - b.center.x, floor + height - 0.8f - b.min.y, to.z - b.center.z);
            }

            foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = pieces.layer;
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>())
                if (r.GetComponent<Collider>() == null && r.TryGetComponent(out MeshFilter mf) && mf.sharedMesh != null)
                    r.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;

            KeepOpen(root, line, seabed, origin.y, pieces.layer);
            foreach (var w in walls) Settle(w, seabed, float.MinValue);   // shoved sideways, maybe out over lower sand
            var cave = root.gameObject.AddComponent<ReefCave>();
            foreach (var (at, _, end) in line)
                cave.line.Add(new ReefCave.Point { at = new Vector3(at.x, Floor(seabed, at, origin.y) + ClearHeight, at.z), mouth = end });
            return root.gameObject;
        }

        // Points every Step metres along the passage, in world space, with the way it runs; the first and last are ends.
        static void Sample(Transform root, Vector3[] passage, List<(Vector3, Vector3, bool)> into)
        {
            float total = 0f;
            for (int i = 1; i < passage.Length; i++) total += Vector3.Distance(passage[i - 1], passage[i]);
            int n = Mathf.Max(2, Mathf.RoundToInt(total / Step) + 1);
            for (int k = 0; k < n; k++)
            {
                float want = total * k / (n - 1), run = 0f;
                for (int i = 1; i < passage.Length; i++)
                {
                    float seg = Vector3.Distance(passage[i - 1], passage[i]);
                    if (run + seg >= want - 1e-3f || i == passage.Length - 1)
                    {
                        Vector3 p = Vector3.Lerp(passage[i - 1], passage[i], seg > 0f ? Mathf.Clamp01((want - run) / seg) : 0f);
                        Vector3 dir = root.TransformDirection((passage[i] - passage[i - 1]).normalized);
                        into.Add((root.TransformPoint(p), dir, k == 0 || k == n - 1));
                        break;
                    }
                    run += seg;
                }
            }
        }

        // A wall rock: long side along the passage, tall enough to hold up the roof, its inner face on the passage's edge.
        static Transform Wall(Transform root, ReefPieces pieces, System.Random rng, MeshCollider seabed, Vector3 edge,
                         Vector3 outward, Vector3 along, float height)
        {
            var rock = Make(Pick(pieces.caveWalls, rng), root);
            Bounds b0 = Measure(rock);
            float spin = b0.size.x > b0.size.z ? 0f : 90f;   // the rock's long side...
            float face = Mathf.Atan2(along.x, along.z) * Mathf.Rad2Deg;
            rock.rotation = Quaternion.Euler(0f, face + spin + Mathf.Lerp(-90f, 90f, (float)rng.NextDouble()) * 0.25f + 90f, 0f) * rock.rotation;
            float floor = Floor(seabed, edge, edge.y);
            float tall = height + WallSink + Mathf.Lerp(0.5f, 2.5f, (float)rng.NextDouble());
            rock.localScale *= Mathf.Clamp(tall / Mathf.Max(0.1f, Measure(rock).size.y), 0.8f, 4f);
            Bounds b = Measure(rock);
            float thick = Mathf.Abs(outward.x) * b.extents.x + Mathf.Abs(outward.z) * b.extents.z;
            Vector3 to = edge + outward * thick * 0.9f;
            rock.position += new Vector3(to.x - b.center.x, floor - WallSink - b.min.y, to.z - b.center.z);
            Settle(rock, seabed, floor + height + 0.5f);
            return rock;
        }

        // Sink a rock standing on the sand until its bottom is under the lowest sand beneath any of it: on a slope
        // the downhill side would otherwise hang in the water, showing its underside (some rocks have none). Grown
        // (up to double) if it then no longer reaches `minTop` (the roof it holds up).
        static void Settle(Transform rock, MeshCollider seabed, float minTop)
        {
            Bounds b = Measure(rock);
            float lowest = float.MaxValue;
            for (int x = 0; x <= 2; x++)
                for (int z = 0; z <= 2; z++)
                {
                    var p = new Vector3(Mathf.Lerp(b.min.x, b.max.x, x * 0.5f), 0f, Mathf.Lerp(b.min.z, b.max.z, z * 0.5f));
                    lowest = Mathf.Min(lowest, Floor(seabed, p, float.MaxValue));
                }
            if (lowest == float.MaxValue) return;
            float want = lowest - WallSink;
            if (b.min.y > want) rock.position += Vector3.up * (want - b.min.y);
            b = Measure(rock);
            if (b.max.y < minTop)
            {
                // Taller only: growing it all round would push it out across the passage.
                var sc = rock.localScale;
                float k = Mathf.Min(2f, (minTop - b.min.y) / Mathf.Max(0.1f, b.size.y));
                Vector3 up = rock.InverseTransformDirection(Vector3.up);   // the rock's own axis nearest world up
                Vector3 ax = new Vector3(Mathf.Abs(up.x), Mathf.Abs(up.y), Mathf.Abs(up.z));
                if (ax.x >= ax.y && ax.x >= ax.z) sc.x *= k; else if (ax.y >= ax.z) sc.y *= k; else sc.z *= k;
                rock.localScale = sc;
                Bounds g = Measure(rock);
                rock.position += new Vector3(b.center.x - g.center.x, b.min.y - g.min.y, b.center.z - g.center.z);
            }
        }

        // A roof slab: its long side across the passage, resting on the walls.
        static void Roof(Transform root, ReefPieces pieces, System.Random rng, Vector3 at, float floor, Vector3 side,
                         float width, float height)
        {
            var rock = Make(Pick(pieces.caveRoofs, rng), root);
            Bounds b0 = Measure(rock);
            float spin = b0.size.x > b0.size.z ? 0f : 90f;
            float across = Mathf.Atan2(side.x, side.z) * Mathf.Rad2Deg - 90f;
            rock.rotation = Quaternion.Euler(Mathf.Lerp(-8f, 8f, (float)rng.NextDouble()),
                                             across + spin + Mathf.Lerp(-20f, 20f, (float)rng.NextDouble()),
                                             Mathf.Lerp(-8f, 8f, (float)rng.NextDouble())) * rock.rotation;
            float span = width + Mathf.Lerp(6f, 9f, (float)rng.NextDouble());
            Bounds b = Measure(rock);
            float reach = Mathf.Abs(side.x) * b.size.x + Mathf.Abs(side.z) * b.size.z;
            rock.localScale *= Mathf.Clamp(span / Mathf.Max(0.1f, reach), 0.8f, 4f);
            b = Measure(rock);
            rock.position += new Vector3(at.x - b.center.x, floor + height - b.min.y, at.z - b.center.z);
        }

        // Shove every rock that pokes into a passage's open tube back out of it: walls sideways, roofs up.
        static void KeepOpen(Transform root, List<(Vector3 at, Vector3 along, bool end)> line, MeshCollider seabed,
                             float baseY, int layer)
        {
            // The passages, plus a stretch out past each end: a wall rock by the mouth can reach across the way in.
            var segs = new List<(Vector3 a, Vector3 b)>();
            for (int i = 0; i < line.Count; i++)
            {
                bool linkNext = i + 1 < line.Count && Vector3.Distance(line[i].at, line[i + 1].at) <= Step * 1.6f;
                bool linkPrev = i > 0 && Vector3.Distance(line[i].at, line[i - 1].at) <= Step * 1.6f;
                if (linkNext) segs.Add((line[i].at, line[i + 1].at));
                if (linkNext == linkPrev) continue;   // inside a passage (or a lone point)
                Vector3 outward = line[i].at - (linkNext ? line[i + 1].at : line[i - 1].at);
                outward.y = 0f;
                if (outward.sqrMagnitude > 1e-4f) segs.Add((line[i].at, line[i].at + outward.normalized * MouthApproach));
            }

            var hits = new Collider[64];
            for (int pass = 0; pass < ShovePasses; pass++)
            {
                Physics.SyncTransforms();
                bool moved = false;
                foreach (var (a, b) in segs)
                {
                    float ya = Floor(seabed, a, baseY) + ClearHeight, yb = Floor(seabed, b, baseY) + ClearHeight;
                    Vector3 pa = new Vector3(a.x, ya, a.z), pb = new Vector3(b.x, yb, b.z);
                    int n = Physics.OverlapCapsuleNonAlloc(pa, pb, ClearRadius, hits, 1 << layer, QueryTriggerInteraction.Ignore);
                    for (int h = 0; h < n; h++)
                    {
                        var rock = RockOf(hits[h].transform, root);
                        if (rock == null) continue;
                        Vector3 mid = (pa + pb) * 0.5f;
                        Bounds rb = Measure(rock);
                        Vector3 away = rb.center - mid;
                        // Rock that stands on the sand (a wall) goes sideways, never up: lifting it would bare its
                        // underside, and some of the pack's rocks have none. Rock up off the sand (a roof) goes up.
                        if (rb.min.y > mid.y - ClearHeight + 0.5f) away = Vector3.up;
                        else { away.y = 0f; if (away.sqrMagnitude < 1e-4f) away = Vector3.Cross(Vector3.up, pb - pa); }
                        rock.position += away.normalized * Shove;
                        moved = true;
                    }
                }
                if (!moved) return;
            }
        }

        static Transform RockOf(Transform t, Transform root)
        {
            while (t != null && t.parent != root) t = t.parent;
            return t;
        }

        static float Floor(MeshCollider seabed, Vector3 p, float fallback)
        {
            Bounds area = seabed.bounds;
            return seabed.Raycast(new Ray(new Vector3(p.x, area.max.y + 5f, p.z), Vector3.down), out var h, area.size.y + 10f)
                ? h.point.y : fallback;
        }

        static Transform Make(GameObject prefab, Transform parent) => Object.Instantiate(prefab, parent).transform;

        static GameObject Pick(GameObject[] from, System.Random rng)
        {
            for (int tries = 0; tries < 8; tries++)
            {
                var g = from[rng.Next(from.Length)];
                if (g != null) return g;
            }
            return from[0];
        }

        static Bounds Measure(Transform t)
        {
            var rs = t.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(t.position, Vector3.zero);
            Bounds b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }
    }
}

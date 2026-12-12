using System.Collections.Generic;
using UnityEngine;

namespace FishGame
{
    /// <summary>
    /// Builds the chase pillars at <see cref="ReefLayout.Pillars"/>: a tall rock on end with a cap and rubble at its
    /// foot, thick enough to circle round and break the shark's line of sight. Rebuilt whenever the seabed settles,
    /// from the layout's seed, so every machine has the same pillars (they're plain scenery, not networked).
    /// </summary>
    public static class ReefPillars
    {
        static readonly List<GameObject> s_spawned = new List<GameObject>();
        static ReefPieces s_pieces;
        static Transform s_root;

        /// <summary>The pillars standing now (for <see cref="SceneryIndex"/>).</summary>
        public static IEnumerable<GameObject> Spawned => s_spawned;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            s_spawned.Clear();
            TerrainNetSync.SeabedChanged -= Build;
            TerrainNetSync.SeabedChanged += Build;
        }

        static void Build()
        {
            foreach (var go in s_spawned)
                if (go != null) { go.SetActive(false); Object.Destroy(go); }   // off now: the reef is placed this frame
            s_spawned.Clear();

            if (ReefLayout.Pillars.Count == 0 && !ReefLayout.HasCave && ReefLayout.CliffCaves.Count == 0) return;
            if (s_pieces == null) s_pieces = Resources.Load<ReefPieces>("Reef/ReefPieces");
            if (s_pieces == null || s_pieces.columns == null || s_pieces.columns.Length == 0)
            {
                Debug.LogWarning("[ReefPillars] No Resources/Reef/ReefPieces with columns - no pillars.");
                return;
            }
            var terrain = Object.FindAnyObjectByType<TestTerrain>();
            if (terrain == null || !terrain.TryGetComponent(out MeshCollider seabed) || seabed.sharedMesh == null) return;
            if (s_root == null) s_root = new GameObject("Reef Pillars").transform;

            var rng = new System.Random(unchecked(ReefLayout.Seed * 2654435 + 97));
            for (int i = 0; i < ReefLayout.Pillars.Count; i++)
            {
                var spot = ReefLayout.Pillars[i];
                if (!Ground(seabed, spot.position, out Vector3 foot)) continue;
                s_spawned.Add(Pillar(foot, spot, i, rng, seabed));
            }
            int pillars = s_spawned.Count;
            var cave = Cave(rng, seabed);
            if (cave != null) s_spawned.Add(cave);
            int cliff = 0;
            foreach (var spot in ReefLayout.CliffCaves)
            {
                var c = CliffCave(spot, rng, seabed);
                if (c != null) { s_spawned.Add(c); cliff++; }
            }
            Debug.Log($"[ReefPillars] Built {pillars} pillars, {cliff} cliff caves" + (cave != null ? $" and the cave ({cave.name})." : "."));
        }

        static GameObject Pillar(Vector3 foot, ReefLayout.Spot spot, int index, System.Random rng, MeshCollider seabed)
        {
            var p = s_pieces;
            var root = new GameObject($"Pillar {index + 1}").transform;
            root.SetParent(s_root, false);
            root.position = foot;

            // The body: a long rock stood on end, to the rolled height.
            var column = Make(Pick(p.columns, rng), root);
            float height = Mathf.Lerp(p.columnHeight.x, p.columnHeight.y, (float)rng.NextDouble()) * spot.scale;
            StandOnEnd(column, spot.yaw, height);
            Bounds body = Measure(column);
            column.position += new Vector3(foot.x - body.center.x, foot.y - p.sink - body.min.y, foot.z - body.center.z);
            body = Measure(column);

            // A cap on top, a little off centre and turned, so the top reads as rock, not a cut stump.
            if (p.caps != null && p.caps.Length > 0)
            {
                var cap = Make(Pick(p.caps, rng), root);
                cap.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f) * cap.rotation;
                cap.localScale *= Mathf.Lerp(0.9f, 1.25f, (float)rng.NextDouble()) * spot.scale;
                Bounds c = Measure(cap);
                Vector2 off = Random2(rng) * body.extents.x * 0.25f;
                cap.position += new Vector3(body.center.x + off.x - c.center.x, body.max.y - c.extents.y * 0.6f - c.min.y,
                                            body.center.z + off.y - c.center.z);
            }

            // Rubble round the foot.
            if (p.rubble != null && p.rubble.Length > 0)
            {
                int n = rng.Next(p.rubbleCount.x, p.rubbleCount.y + 1);
                float reach = Mathf.Max(body.extents.x, body.extents.z);
                for (int k = 0; k < n; k++)
                {
                    float a = (float)(rng.NextDouble() * Mathf.PI * 2f);
                    float d = reach + Mathf.Lerp(0.5f, 2.5f, (float)rng.NextDouble());
                    var at = new Vector3(foot.x + Mathf.Cos(a) * d, foot.y, foot.z + Mathf.Sin(a) * d);
                    if (!Ground(seabed, at, out Vector3 g)) continue;
                    var r = Make(Pick(p.rubble, rng), root);
                    r.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f) * r.rotation;
                    r.localScale *= Mathf.Lerp(1f, 2f, (float)rng.NextDouble());
                    Bounds b = Measure(r);
                    r.position += new Vector3(g.x - b.center.x, g.y - b.extents.y * 0.4f - b.min.y, g.z - b.center.z);
                }
            }

            foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = p.layer;
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>())
                if (r.GetComponent<Collider>() == null && r.TryGetComponent(out MeshFilter mf) && mf.sharedMesh != null)
                    r.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
            return root.gameObject;
        }

        // The centrepiece: a rock cave with a passage straight through (with a kink) and a branch out a side: three
        // mouths. Its floor line is the lowest sand under its footprint (ReefLayout flattened it).
        static GameObject Cave(System.Random rng, MeshCollider seabed)
        {
            if (!ReefLayout.HasCave || !HasCavePieces) return null;
            var spot = ReefLayout.Cave;
            float lowest = float.MaxValue;
            for (int i = 0; i < 9; i++)
            {
                float a = i * Mathf.PI * 2f / 8f, d = i == 8 ? 0f : 14f;
                if (Ground(seabed, spot.position + new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d), out Vector3 g))
                    lowest = Mathf.Min(lowest, g.y);
            }
            if (lowest == float.MaxValue) return null;
            float J(float a) => Mathf.Lerp(-a, a, (float)rng.NextDouble());
            float bend = J(3f), side = rng.NextDouble() < 0.5 ? 1f : -1f;
            var passages = new[]
            {
                new[] { new Vector3(-20f, 0f, J(2f)), new Vector3(-7f, 0f, bend), new Vector3(7f, 0f, -bend), new Vector3(20f, 0f, J(2f)) },
                new[] { new Vector3(0f, 0f, 0f), new Vector3(J(3f), 0f, side * 9f), new Vector3(J(5f), 0f, side * 17f) },
            };
            return ReefCaveBuilder.Build("Cave", s_root, new Vector3(spot.position.x, lowest, spot.position.z), spot.yaw,
                                         passages, s_pieces.caveBore.x, s_pieces.caveBore.y, s_pieces, rng, seabed);
        }

        // A cliff cave at the foot of the drop-off: a short passage in from its mouth (facing the deep, model -Z), then
        // out along the foot of the cliff to one side. Its floor line is the levelled sand under its chamber.
        static GameObject CliffCave(ReefLayout.Spot spot, System.Random rng, MeshCollider seabed)
        {
            if (!HasCavePieces) return null;
            if (!Ground(seabed, ReefLayout.CliffChamber(spot), out Vector3 floor)) return null;
            float side = rng.NextDouble() < 0.5 ? 1f : -1f;
            var passages = new[]
            {
                new[] { new Vector3(0f, 0f, -12f), new Vector3(0f, 0f, -3f) },
                new[] { new Vector3(0f, 0f, -3f), new Vector3(side * 8f, 0f, -2.5f), new Vector3(side * 16f, 0f, -3.5f) },
            };
            return ReefCaveBuilder.Build("Cliff Cave", s_root, new Vector3(spot.position.x, floor.y, spot.position.z), spot.yaw,
                                         passages, s_pieces.caveBore.x - 0.5f, s_pieces.caveBore.y - 0.5f, s_pieces, rng, seabed);
        }

        static bool HasCavePieces =>
            s_pieces.caveWalls != null && s_pieces.caveWalls.Length > 0 && s_pieces.caveRoofs != null && s_pieces.caveRoofs.Length > 0;

        // Turn the rock so its longest side points up, spun to yaw, and scale it to height.
        static void StandOnEnd(Transform rock, float yaw, float height)
        {
            rock.rotation = Quaternion.identity;
            Vector3 size = Measure(rock).size;
            Quaternion onEnd = size.z >= size.x && size.z >= size.y ? Quaternion.Euler(-90f, 0f, 0f)
                             : size.x >= size.y ? Quaternion.Euler(0f, 0f, 90f)
                             : Quaternion.identity;
            rock.rotation = Quaternion.Euler(0f, yaw, 0f) * onEnd;
            float tall = Mathf.Max(0.1f, Measure(rock).size.y);
            rock.localScale *= height / tall;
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

        static Vector2 Random2(System.Random rng)
        {
            float a = (float)(rng.NextDouble() * Mathf.PI * 2f);
            return new Vector2(Mathf.Cos(a), Mathf.Sin(a));
        }

        static Bounds Measure(Transform t)
        {
            var rs = t.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(t.position, Vector3.zero);
            Bounds b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        static bool Ground(MeshCollider seabed, Vector3 p, out Vector3 at)
        {
            Bounds area = seabed.bounds;
            bool hit = seabed.Raycast(new Ray(new Vector3(p.x, area.max.y + 5f, p.z), Vector3.down), out var h, area.size.y + 10f);
            at = hit ? h.point : default;
            return hit;
        }
    }
}

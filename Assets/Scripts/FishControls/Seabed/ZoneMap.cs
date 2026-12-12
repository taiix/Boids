using UnityEngine;
using UnityEngine.InputSystem;

namespace FishGame
{
    /// <summary>
    /// Debug map of this match's reef layout (editor and development builds only): shows a top-down map with the
    /// kelp, coral and open-sand zones, the drop-off past the cliff, pillars, caves and rock formations, and where the
    /// camera is. Toggled with the / key. The zone under the camera is named under the map.
    /// </summary>
    public class ZoneMap : MonoBehaviour
    {
        const Key ToggleKey = Key.Slash;
        const int Res = 256;          // map texture, pixels a side
        const float Size = 360f;      // on screen, pixels a side

        static readonly Color Kelp = new Color(0.22f, 0.62f, 0.25f);
        static readonly Color Coral = new Color(0.93f, 0.42f, 0.55f);
        static readonly Color Sand = new Color(0.93f, 0.85f, 0.6f);
        static readonly Color Plain = new Color(0.3f, 0.42f, 0.5f);
        static readonly Color Drop = new Color(0.06f, 0.12f, 0.3f);

        bool _shown;
        int _seed;
        Texture2D _map, _dot;
        Vector2 _min, _max;   // world x/z the map covers
        GUIStyle _label;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create()
        {
            if (!Debug.isDebugBuild) return;
            var go = new GameObject("Zone Map (/)");
            DontDestroyOnLoad(go);
            go.AddComponent<ZoneMap>();
        }

        void Update()
        {
            if (Keyboard.current != null && Keyboard.current[ToggleKey].wasPressedThisFrame) _shown = !_shown;
        }

        void OnDestroy()
        {
            if (_map) Destroy(_map);
            if (_dot) Destroy(_dot);
        }

        void OnGUI()
        {
            if (!_shown) return;
            _label ??= new GUIStyle(GUI.skin.label) { fontSize = 14, richText = true };
            var walls = ArenaWalls.Instance;
            if (!ReefLayout.HasZones || walls == null)
            {
                GUI.Label(new Rect(20, 20, 400, 24), "No reef layout in this scene", _label);
                return;
            }
            if (_map == null || _seed != ReefLayout.Seed) Bake(walls);

            var box = new Rect(Screen.width - Size - 20f, 20f, Size, Size);
            GUI.color = new Color(0, 0, 0, 0.6f);
            GUI.DrawTexture(new Rect(box.x - 4, box.y - 4, box.width + 8, box.height + 64), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.DrawTexture(box, _map);

            foreach (var s in ReefLayout.Formations) Dot(box, s.position, 7f, new Color(0.45f, 0.33f, 0.25f));
            foreach (var s in ReefLayout.Pillars) Dot(box, s.position, 8f, new Color(0.85f, 0.85f, 0.85f));
            if (ReefLayout.HasCave) Dot(box, ReefLayout.Cave.position, 14f, Color.black);
            foreach (var s in ReefLayout.CliffCaves) Dot(box, ReefLayout.CliffChamber(s), 11f, Color.black);

            var cam = Camera.main;
            string here = "";
            if (cam != null)
            {
                Vector3 p = cam.transform.position;
                Dot(box, p, 10f, Color.red);
                Vector3 f = cam.transform.forward; f.y = 0f;
                if (f.sqrMagnitude > 1e-4f) Dot(box, p + f.normalized * 10f, 5f, Color.red);
                var zone = ReefLayout.ZoneAt(p);
                here = ReefLayout.OnDropOff(p) ? "drop-off" : zone == ReefLayout.ZoneKind.None ? "no zone" : zone.ToString().ToLower();
            }
            GUI.color = Color.white;
            GUI.Label(new Rect(box.x, box.yMax + 4, box.width, 22),
                $"Here: <b>{here}</b>    seed {ReefLayout.Seed}", _label);
            GUI.Label(new Rect(box.x, box.yMax + 26, box.width, 22),
                "<color=#3a9e40>kelp</color>  <color=#ed6b8c>coral</color>  <color=#eed99a>sand</color>  " +
                "<color=#3a5a9a>drop-off</color>  <color=#d9d9d9>pillar</color>  <color=#8a6040>rock</color>  cave",
                _label);
        }

        void Dot(Rect box, Vector3 world, float size, Color c)
        {
            Vector2 m = new Vector2(Mathf.InverseLerp(_min.x, _max.x, world.x), Mathf.InverseLerp(_min.y, _max.y, world.z));
            if (m.x <= 0f || m.x >= 1f || m.y <= 0f || m.y >= 1f) return;
            float x = box.x + m.x * box.width, y = box.yMax - m.y * box.height;   // +z is up on the map
            GUI.color = c;
            GUI.DrawTexture(new Rect(x - size * 0.5f, y - size * 0.5f, size, size), _dot);
        }

        // Paint the zones once per layout: each pixel asks the layout what it is.
        void Bake(ArenaWalls walls)
        {
            _seed = ReefLayout.Seed;
            _min = new Vector2(float.MaxValue, float.MaxValue);
            _max = new Vector2(float.MinValue, float.MinValue);
            for (int i = 0; i < walls.Count; i++)
                if (walls.Describe(i, out var home, out _, out _, out _, out _, out _))
                {
                    _min = Vector2.Min(_min, new Vector2(home.x, home.z));
                    _max = Vector2.Max(_max, new Vector2(home.x, home.z));
                }
            // Square, so circles stay round.
            Vector2 mid = (_min + _max) * 0.5f;
            float half = Mathf.Max(_max.x - _min.x, _max.y - _min.y) * 0.5f + 2f;
            _min = mid - Vector2.one * half;
            _max = mid + Vector2.one * half;

            if (_map == null) _map = new Texture2D(Res, Res, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            var px = new Color32[Res * Res];
            for (int y = 0; y < Res; y++)
                for (int x = 0; x < Res; x++)
                {
                    var p = new Vector3(Mathf.Lerp(_min.x, _max.x, (x + 0.5f) / Res), 0f, Mathf.Lerp(_min.y, _max.y, (y + 0.5f) / Res));
                    Color c;
                    if (!Inside(walls, p)) c = new Color(0, 0, 0, 0);
                    else if (ReefLayout.OnDropOff(p)) c = Drop;
                    else
                        c = ReefLayout.ZoneAt(p) switch
                        {
                            ReefLayout.ZoneKind.Kelp => Kelp,
                            ReefLayout.ZoneKind.Coral => Coral,
                            ReefLayout.ZoneKind.Sand => Sand,
                            _ => Plain,
                        };
                    px[y * Res + x] = c;
                }
            _map.SetPixels32(px);
            _map.Apply();

            if (_dot == null)
            {
                const int d = 32;
                _dot = new Texture2D(d, d, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
                var dp = new Color32[d * d];
                for (int y = 0; y < d; y++)
                    for (int x = 0; x < d; x++)
                    {
                        float r = new Vector2(x + 0.5f - d * 0.5f, y + 0.5f - d * 0.5f).magnitude / (d * 0.5f);
                        dp[y * d + x] = new Color(1, 1, 1, Mathf.Clamp01((1f - r) * 6f));
                    }
                _dot.SetPixels32(dp);
                _dot.Apply();
            }
        }

        static bool Inside(ArenaWalls walls, Vector3 p)
        {
            for (int i = 0; i < walls.Count; i++)
                if (walls.Describe(i, out var home, out var outward, out _, out _, out _, out _)
                    && Vector3.Dot(new Vector3(p.x - home.x, 0f, p.z - home.z), outward) > 0f)
                    return false;
            return true;
        }
    }
}

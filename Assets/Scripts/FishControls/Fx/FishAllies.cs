using System.Collections.Generic;
using Mirror;
using UnityEngine;
using UnityEngine.Rendering;

namespace FishGame
{
    /// <summary>
    /// Fish players can always find each other: on a fish player's own screen every other fish still in the
    /// water gets a soft glow drawn over its body that shows through fog and rocks (RoundScreen adds a name
    /// tag and distance). The shark's screen never gets any of it, and nothing is sent over the network.
    ///
    /// The glow is a second copy of each teammate's mesh, skinned to the same bones so it swims along, drawn
    /// with Resources/WaterFxLibrary's allyGlow material (additive, no depth test, no fog).
    ///
    /// When a ghost reveals the shark (<see cref="FishPlayer.GhostRevealed"/>), the fish still in the water see
    /// it the same way for a few seconds, with a red marker and its distance (held at the screen edge when
    /// it's off to the side). The shark is told it's been seen; the ghosts that it worked.
    /// </summary>
    public class FishAllies : MonoBehaviour
    {
        static FishAllies s_instance;

        /// <summary>Teammates currently marked for the local fish (empty for the shark).</summary>
        public static readonly List<FishPlayer> Marked = new List<FishPlayer>();

        /// <summary>Start marking teammates in the current (game) scene, once.</summary>
        public static void Show()
        {
            if (s_instance != null) return;
            s_instance = new GameObject("FishAllies").AddComponent<FishAllies>();
        }

        readonly Dictionary<FishPlayer, List<GameObject>> _glows = new Dictionary<FishPlayer, List<GameObject>>();
        readonly List<FishPlayer> _drop = new List<FishPlayer>();
        // Sharks a ghost revealed, until when (Time.time).
        readonly Dictionary<FishPlayer, float> _revealedSharks = new Dictionary<FishPlayer, float>();
        readonly List<FishPlayer> _glowing = new List<FishPlayer>();   // teammates + revealed sharks
        static readonly Color SharkMark = new Color(1f, 0.36f, 0.42f);
        GUIStyle _label;

        void OnEnable() => FishPlayer.GhostRevealed += OnGhostRevealed;
        void OnDisable() => FishPlayer.GhostRevealed -= OnGhostRevealed;

        void OnDestroy()
        {
            if (s_instance == this) s_instance = null;
            Marked.Clear();
        }

        /// <summary>The local fish's Sweep skill: every shark is marked on this machine only, for a while. The shark is
        /// not told (unlike a ghost's reveal).</summary>
        public static void SweepSharks(float seconds)
        {
            var me = Local();
            if (s_instance == null || me == null || me.IsSharkBody || me.IsOut) return;
            foreach (var fp in FishPlayer.All)
                if (fp != null && fp.IsSharkBody && !fp.IsOut) s_instance._revealedSharks[fp] = Time.time + seconds;
        }

        float _shoalUntil;
        BoidsManager[] _schools;
        static readonly Color SchoolMark = new Color(0.35f, 0.85f, 0.95f);

        /// <summary>The local fish's Shoal skill: the schools near it are marked on this machine only.</summary>
        public static void ShoalLocal(float seconds)
        {
            if (s_instance == null) return;
            var me = Local();
            if (me != null && (me.IsSharkBody || me.IsOut)) return;
            s_instance._shoalUntil = Time.time + seconds;
            s_instance._schools = FindObjectsByType<BoidsManager>(FindObjectsInactive.Exclude);
        }

        struct Ripple { public Vector3 at; public string who; public float until; }
        readonly List<Ripple> _ripples = new List<Ripple>();
        const float RippleSeconds = 4f;

        /// <summary>The local fish's Listen skill: the shark just heard a fish here (named if heard clearly).</summary>
        public static void ListenRipple(Vector3 at, string who)
        {
            var me = Local();
            if (s_instance == null || me == null || me.IsSharkBody || me.IsOut) return;
            s_instance._ripples.Add(new Ripple { at = at, who = who, until = Time.time + RippleSeconds });
            if (s_instance._ripples.Count > 8) s_instance._ripples.RemoveAt(0);
        }

        void OnGhostRevealed(FishPlayer shark, float seconds, string by)
        {
            var me = Local();
            if (me == null || shark == null) return;
            if (GameAudio.Lib != null) GameAudio.Play(GameAudio.Lib.ghostHint, 0.8f);
            if (me == shark) { MatchHud.Flash("A ghost revealed you to the fish!", 2.5f); return; }
            if (me.IsOut) { MatchHud.Flash(me.CanGhostHint ? $"{by} showed the shark to the fish" : "The fish can see the shark", 2.5f); return; }
            if (me.IsSharkBody) return;
            _revealedSharks[shark] = Time.time + seconds;
            MatchHud.Flash($"A ghost shows you the shark! ({by})", 2.5f);
        }

        void Update()
        {
            var me = Local();
            bool fishView = me != null && !me.IsSharkBody;

            Marked.Clear();
            if (fishView)
                foreach (var fp in FishPlayer.All)
                    if (IsTeammate(fp, me)) Marked.Add(fp);

            // A shark a ghost revealed glows like a teammate while it lasts (only to fish still in the water).
            _drop.Clear();
            foreach (var kv in _revealedSharks)
                if (kv.Key == null || Time.time > kv.Value || !fishView || me.IsOut) _drop.Add(kv.Key);
            foreach (var shark in _drop) _revealedSharks.Remove(shark);
            _glowing.Clear();
            _glowing.AddRange(Marked);
            _glowing.AddRange(_revealedSharks.Keys);

            // Glows on, for new teammates; off, for any that left the water (or if we're the shark now).
            var lib = WaterFxLibrary.Get();
            if (lib != null && lib.allyGlow != null)
                foreach (var fp in _glowing)
                    if (!_glows.ContainsKey(fp)) _glows[fp] = AddGlow(fp, lib.allyGlow);

            _drop.Clear();
            foreach (var kv in _glows)
                if (kv.Key == null || !_glowing.Contains(kv.Key)) _drop.Add(kv.Key);
            foreach (var fp in _drop)
            {
                foreach (var go in _glows[fp]) if (go != null) Destroy(go);
                _glows.Remove(fp);
            }

            // Not in a screenshot (F1, ScreenshotMode).
            bool show = !ScreenshotMode.Hidden;
            foreach (var kv in _glows)
                foreach (var go in kv.Value)
                    if (go != null && go.activeSelf != show) go.SetActive(show);
        }

        // A team zone (Hush): a marker at its centre that says whether you are inside it, so nobody has to guess where
        // the bubble ends. Fish only; the shark never gets one.
        struct Zone { public Vector3 at; public float radius, until; public string name; }
        readonly List<Zone> _zones = new List<Zone>();
        static readonly Color ZoneMark = new Color(0.55f, 0.9f, 0.95f);

        public static void MarkZone(Vector3 at, float radius, float seconds, string name)
        {
            var me = Local();
            if (s_instance == null || me == null || me.IsSharkBody || me.IsOut) return;
            s_instance._zones.Add(new Zone { at = at, radius = radius, until = Time.time + seconds, name = name });
            if (s_instance._zones.Count > 4) s_instance._zones.RemoveAt(0);
        }

        void DrawZone(Zone z, Camera cam, FishPlayer me, float w, float h, float inset)
        {
            float away = Vector3.Distance(me.transform.position, z.at);
            string text = away <= z.radius ? z.name + "  INSIDE" : $"{z.name}  {away - z.radius:0} m to edge";
            DrawPointText(z.at, text, ZoneMark, Mathf.Clamp01((z.until - Time.time) / 1f), cam, w, h, inset);
        }

        void OnGUI()
        {
            _ripples.RemoveAll(r => Time.time > r.until);
            _zones.RemoveAll(z => Time.time > z.until);
            bool shoaling = Time.time < _shoalUntil;
            if ((_revealedSharks.Count == 0 && _ripples.Count == 0 && _zones.Count == 0 && !shoaling) || MatchHud.RoundOver || ScreenshotMode.Hidden) return;
            var cam = WaterFx.ViewCamera; // Camera.main is null for a networked player (its camera isn't tagged)
            var me = Local();
            if (cam == null || me == null) return;
            if (_label == null)
                _label = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperCenter, fontSize = 14, fontStyle = FontStyle.Bold };
            _label.normal.textColor = SharkMark;
            float w = Screen.width, h = Screen.height, inset = Mathf.Min(w, h) * 0.06f;
            HudMarkers.Begin();
            foreach (var r in _ripples) DrawRipple(r, cam, me, w, h, inset);
            if (shoaling) DrawShoal(cam, me, w, h, inset);
            foreach (var z in _zones) DrawZone(z, cam, me, w, h, inset);
            foreach (var shark in _revealedSharks.Keys)
            {
                if (shark == null) continue;
                Vector3 sp = cam.WorldToScreenPoint(shark.transform.position);
                string text = $"SHARK  {Vector3.Distance(me.transform.position, shark.transform.position):0} m";
                bool onScreen = sp.z > 0f && sp.x > inset && sp.x < w - inset && sp.y > inset && sp.y < h - inset;
                if (onScreen)
                {
                    float size = Mathf.Clamp(900f / sp.z, 40f, 140f);
                    // brackets and the label under them, as one box kept off the HUD's panels
                    var at = HudMarkers.Place(new Vector2(sp.x, h - sp.y + 12f), new Vector2(Mathf.Max(size, 140f), size + 24f), false) - new Vector2(0f, 12f);
                    SharkTargeting.DrawBrackets(at, size, SharkMark);
                    GUI.Label(new Rect(at.x - 70f, at.y + size * 0.5f + 2f, 140f, 22f), text, _label);
                }
                else
                {
                    var at = HudMarkers.Place(SharkTargeting.EdgePoint(sp, inset) + new Vector2(0f, 12f), new Vector2(140f, 48f), true) - new Vector2(0f, 12f);
                    SharkTargeting.DrawDiamond(at, 18f, SharkMark);
                    GUI.Label(new Rect(at.x - 70f, at.y + 12f, 140f, 22f), text, _label);
                }
            }
        }

        // The Shoal skill: the three nearest schools, held at the screen edge when off to the side.
        void DrawShoal(Camera cam, FishPlayer me, float w, float h, float inset)
        {
            float a = Mathf.Clamp01((_shoalUntil - Time.time) / 1.5f);
            Vector3 here = me.transform.position;
            if (_schools == null) return;
            var centres = new List<Vector3>();
            foreach (var m in _schools)
                if (m != null && m.isActiveAndEnabled) centres.Add(m.SchoolCenter);
            centres.Sort((x, y) => (x - here).sqrMagnitude.CompareTo((y - here).sqrMagnitude));
            for (int i = 0; i < Mathf.Min(3, centres.Count); i++)
                DrawPoint(centres[i], "SCHOOL", SchoolMark, a, cam, here, w, h, inset);
        }

        // A diamond over a world point (or held at the screen edge) with its name and distance, in a colour.
        void DrawPoint(Vector3 world, string name, Color color, float alpha, Camera cam, Vector3 here, float w, float h, float inset) =>
            DrawPointText(world, $"{name}  {Vector3.Distance(here, world):0} m", color, alpha, cam, w, h, inset);

        void DrawPointText(Vector3 world, string text, Color color, float alpha, Camera cam, float w, float h, float inset)
        {
            color.a = alpha;
            var old = _label.normal.textColor;
            _label.normal.textColor = color;
            Vector3 sp = cam.WorldToScreenPoint(world);
            bool onScreen = sp.z > 0f && sp.x > inset && sp.x < w - inset && sp.y > inset && sp.y < h - inset;
            Vector2 at = onScreen ? new Vector2(sp.x, h - sp.y) : SharkTargeting.EdgePoint(sp, inset);
            at = HudMarkers.Place(at + new Vector2(0f, 12f), new Vector2(200f, 48f), !onScreen) - new Vector2(0f, 12f);
            SharkTargeting.DrawDiamond(at, 14f, color);
            GUI.Label(new Rect(at.x - 100f, at.y + 12f, 200f, 22f), text, _label);
            _label.normal.textColor = old;
        }

        // A ripple the shark got, as the Listen skill shows it: a diamond (held at the screen edge if it's off to the side)
        // with who was heard and how far, fading over its last second.
        void DrawRipple(Ripple r, Camera cam, FishPlayer me, float w, float h, float inset)
        {
            float a = Mathf.Clamp01((r.until - Time.time) / 1f);
            var color = new Color(1f, 0.78f, 0.3f, a);
            var old = _label.normal.textColor;
            _label.normal.textColor = color;
            Vector3 sp = cam.WorldToScreenPoint(r.at);
            string text = (string.IsNullOrEmpty(r.who) ? "HEARD" : r.who.ToUpperInvariant() + " HEARD") + $"  {Vector3.Distance(me.transform.position, r.at):0} m";
            bool onScreen = sp.z > 0f && sp.x > inset && sp.x < w - inset && sp.y > inset && sp.y < h - inset;
            Vector2 at = onScreen ? new Vector2(sp.x, h - sp.y) : SharkTargeting.EdgePoint(sp, inset);
            at = HudMarkers.Place(at + new Vector2(0f, 12f), new Vector2(200f, 48f), !onScreen) - new Vector2(0f, 12f);
            SharkTargeting.DrawDiamond(at, 16f, color);
            GUI.Label(new Rect(at.x - 100f, at.y + 12f, 200f, 22f), text, _label);
            _label.normal.textColor = old;
        }

        static bool IsTeammate(FishPlayer fp, FishPlayer me) =>
            fp != null && fp != me && fp.isActiveAndEnabled && !fp.IsSharkBody && !fp.IsOut;

        static FishPlayer Local()
        {
            if (!NetworkClient.active) return null;
            return NetworkClient.localPlayer != null ? NetworkClient.localPlayer.GetComponent<FishPlayer>() : null;
        }

        // A copy of each of the fish's meshes in the glow material, riding the same transforms / bones.
        static List<GameObject> AddGlow(FishPlayer fish, Material glow)
        {
            var made = new List<GameObject>();
            foreach (var r in fish.GetComponentsInChildren<Renderer>())
            {
                if (r.gameObject.name == "AllyGlow") continue;
                if (r is SkinnedMeshRenderer smr && smr.sharedMesh != null)
                {
                    var go = new GameObject("AllyGlow");
                    go.transform.SetParent(smr.transform, false);
                    var copy = go.AddComponent<SkinnedMeshRenderer>();
                    copy.sharedMesh = smr.sharedMesh;
                    copy.bones = smr.bones;
                    copy.rootBone = smr.rootBone;
                    copy.localBounds = smr.localBounds;
                    copy.updateWhenOffscreen = true; // far-off teammates are exactly the ones we want
                    copy.sharedMaterials = Repeat(glow, smr.sharedMesh.subMeshCount);
                    Quiet(copy);
                    made.Add(go);
                }
                else if (r is MeshRenderer mr && mr.TryGetComponent(out MeshFilter mf) && mf.sharedMesh != null)
                {
                    var go = new GameObject("AllyGlow");
                    go.transform.SetParent(mr.transform, false);
                    go.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                    var copy = go.AddComponent<MeshRenderer>();
                    copy.sharedMaterials = Repeat(glow, mf.sharedMesh.subMeshCount);
                    Quiet(copy);
                    made.Add(go);
                }
            }
            return made;
        }

        static Material[] Repeat(Material m, int n)
        {
            var a = new Material[Mathf.Max(1, n)];
            for (int i = 0; i < a.Length; i++) a[i] = m;
            return a;
        }

        static void Quiet(Renderer r)
        {
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }
    }
}
